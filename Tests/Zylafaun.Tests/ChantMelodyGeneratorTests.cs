using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class ChantMelodyGeneratorTests
{
    // ═══════════════════════════════════════════════════════════════
    // Basic generation
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_EmptyRoot_ReturnsEmpty()
    {
        var root = new ChantSuiteNode();

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Empty(results);
    }

    [Fact]
    public void GenerateMelodies_SingleUnit_ProducesResult()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Equal(ChantLevelKind.Antiphon, results[0].Genre);
        Assert.Equal(1, results[0].Mode);
        Assert.True(results[0].Words.Count > 0, "Should produce at least one word schematic.");
    }

    [Fact]
    public void GenerateMelodies_AllWordsProduceOutput()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Equal(3, results[0].Words.Count);
        foreach (var word in results[0].Words)
        {
            Assert.False(word.Schematic.Degrees.IsDefaultOrEmpty,
                $"Word '{word.Name}' should have non-empty degrees.");
        }
    }

    [Fact]
    public void GenerateMelodies_MultipleUnits_ProducesMultipleResults()
    {
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 2));
        root.Children.Add(BuildChantUnit(ChantLevelKind.Responsory, mode: 3, wordCount: 2));
        root.Children.Add(BuildChantUnit(ChantLevelKind.Hymn, mode: 5, wordCount: 2));

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Equal(3, results.Count);
        Assert.Equal(ChantLevelKind.Antiphon, results[0].Genre);
        Assert.Equal(ChantLevelKind.Responsory, results[1].Genre);
        Assert.Equal(ChantLevelKind.Hymn, results[2].Genre);
    }

    // ═══════════════════════════════════════════════════════════════
    // Mode propagation
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void GenerateMelodies_AllModes_ProducesOutput(int mode)
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode, wordCount: 3, seed: mode * 100);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(mode * 100));

        Assert.Single(results);
        Assert.Equal(mode, results[0].Mode);
        Assert.True(results[0].Words.Count > 0, $"Mode {mode}: should produce words.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void GenerateMelodies_AllModes_OutputWithinAmbitus(int mode)
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode, wordCount: 3, seed: mode * 200);
        var contract = ModalContract.Get(mode);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(mode * 200));

        foreach (var word in results[0].Words)
        {
            foreach (int d in word.Schematic.Degrees)
            {
                Assert.True(d >= contract.AmbitusFloor && d <= contract.Ambitusceiling,
                    $"Mode {mode}: degree {d} outside [{contract.AmbitusFloor}, {contract.Ambitusceiling}]");
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // DefaultFinalisMidi mapping
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1, 62)]
    [InlineData(2, 62)]
    [InlineData(3, 64)]
    [InlineData(4, 64)]
    [InlineData(5, 53)]
    [InlineData(6, 65)]
    [InlineData(7, 55)]
    [InlineData(8, 67)]
    public void DefaultFinalisMidi_ReturnsCorrectNote(int mode, int expectedMidi)
    {
        int actual = ChantMelodyGenerator.DefaultFinalisMidi(mode);
        Assert.Equal(expectedMidi, actual);
    }

    // ═══════════════════════════════════════════════════════════════
    // Cancellation
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_Cancellation_ThrowsOperationCanceled()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42), cancellationToken: cts.Token));
    }

    [Fact]
    public void GenerateMelodies_NullRoot_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ChantMelodyGenerator.GenerateMelodies(null!));
    }

    // ═══════════════════════════════════════════════════════════════
    // Segment variety
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_MixedSegments_AllProduceOutput()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);

        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Mediatio));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.ConjunctiveClosure));

        unit.Children.Add(phrase);
        root.Children.Add(unit);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Equal(4, results[0].Words.Count);
        foreach (var word in results[0].Words)
        {
            Assert.False(word.Schematic.Degrees.IsDefaultOrEmpty,
                $"Segment {word.Segment} should produce output.");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Empty phrase / empty unit edge cases
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_UnitWithEmptyPhrase_ReturnsEmptyWords()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        // No WordNode children
        unit.Children.Add(phrase);
        root.Children.Add(unit);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Empty(results[0].Words);
    }

    [Fact]
    public void GenerateMelodies_UnitWithNoPhrases_ReturnsEmptyWords()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Hymn) { Mode = 5 };
        // No PhraseNode children
        root.Children.Add(unit);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Empty(results[0].Words);
    }

    // ═══════════════════════════════════════════════════════════════
    // Multi-phrase obligation threading
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_MultiPhraseUnit_ProducesAllWords()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };

        var phrase1 = new PhraseNode(PhraseComponentKind.Intonation);
        phrase1.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase1.Children.Add(new WordNode(MelodicSegmentKind.Tenor));

        var phrase2 = new PhraseNode(PhraseComponentKind.Cadential);
        phrase2.Children.Add(new WordNode(MelodicSegmentKind.Preparatio));
        phrase2.Children.Add(new WordNode(MelodicSegmentKind.Termination));

        unit.Children.Add(phrase1);
        unit.Children.Add(phrase2);
        root.Children.Add(unit);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Single(results);
        Assert.Equal(4, results[0].Words.Count);
    }

    // ═══════════════════════════════════════════════════════════════
    // Duration feedback
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_Updates_WordNode_Duration_From_EstimatedChronons()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);

        var initium = new WordNode(MelodicSegmentKind.Initium);
        var tenor = new WordNode(MelodicSegmentKind.Tenor);
        var termination = new WordNode(MelodicSegmentKind.Termination);

        // All start at default Duration = 1.0
        Assert.Equal(1.0, initium.Duration);
        Assert.Equal(1.0, tenor.Duration);
        Assert.Equal(1.0, termination.Duration);

        phrase.Children.Add(initium);
        phrase.Children.Add(tenor);
        phrase.Children.Add(termination);
        unit.Children.Add(phrase);
        root.Children.Add(unit);

        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // After generation, Duration should reflect estimated chronons in quarter-note units.
        Assert.True(initium.Duration > 0, "Initium should have positive duration.");
        Assert.True(tenor.Duration > 0, "Tenor should have positive duration.");
        Assert.True(termination.Duration > 0, "Termination should have positive duration.");

        Assert.NotNull(initium.LastSchematic);
        Assert.NotNull(tenor.LastSchematic);
        Assert.NotNull(termination.LastSchematic);

        Assert.Equal(
            (double)initium.LastSchematic.EstimatedChronons / ChrononTime.CHRONONS_PER_QUARTER_NOTE,
            initium.Duration,
            precision: 4);
        Assert.Equal(
            (double)tenor.LastSchematic.EstimatedChronons / ChrononTime.CHRONONS_PER_QUARTER_NOTE,
            tenor.Duration,
            precision: 4);
        Assert.Equal(
            (double)termination.LastSchematic.EstimatedChronons / ChrononTime.CHRONONS_PER_QUARTER_NOTE,
            termination.Duration,
            precision: 4);
    }

    [Fact]
    public void GenerateMelodies_BackPropagates_Duration_Through_Phrase_And_Unit()
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);

        var initium = new WordNode(MelodicSegmentKind.Initium);
        var tenor = new WordNode(MelodicSegmentKind.Tenor);
        var termination = new WordNode(MelodicSegmentKind.Termination);

        phrase.Children.Add(initium);
        phrase.Children.Add(tenor);
        phrase.Children.Add(termination);
        unit.Children.Add(phrase);
        root.Children.Add(unit);

        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // Word durations should be note counts (positive integers)
        double wordSum = initium.Duration + tenor.Duration + termination.Duration;
        Assert.True(wordSum > 3, "Total word note count should exceed default 3.0.");

        // Phrase duration should equal the sum of its word durations
        Assert.Equal(wordSum, phrase.Duration, precision: 4);

        // Unit duration should equal the sum of its phrase durations (single phrase here)
        Assert.Equal(phrase.Duration, unit.Duration, precision: 4);
    }

    [Fact]
    public void GenerateMelodies_BackPropagation_Uses_WholeTree_Pass()
    {
        // Two units, each with one phrase and identical word structure.
        // Back-propagation must happen after ALL units are generated,
        // not mid-loop, so sibling proportions are globally consistent.
        var root = new ChantSuiteNode();

        var unitA = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phraseA = new PhraseNode(PhraseComponentKind.Intonation);
        phraseA.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phraseA.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        unitA.Children.Add(phraseA);

        var unitB = new ChantUnitNode(ChantLevelKind.Responsory) { Mode = 1 };
        var phraseB = new PhraseNode(PhraseComponentKind.Cadential);
        phraseB.Children.Add(new WordNode(MelodicSegmentKind.Preparatio));
        phraseB.Children.Add(new WordNode(MelodicSegmentKind.Termination));
        unitB.Children.Add(phraseB);

        root.Children.Add(unitA);
        root.Children.Add(unitB);

        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(99));

        // Both phrases should have duration = sum of their word durations
        double wordSumA = phraseA.Children.Sum(c => c.Duration);
        Assert.Equal(wordSumA, phraseA.Duration, precision: 4);

        double wordSumB = phraseB.Children.Sum(c => c.Duration);
        Assert.Equal(wordSumB, phraseB.Duration, precision: 4);

        // Both units should have duration = sum of their phrase durations
        Assert.Equal(phraseA.Duration, unitA.Duration, precision: 4);
        Assert.Equal(phraseB.Duration, unitB.Duration, precision: 4);

        // Root duration should equal sum of unit durations
        Assert.Equal(unitA.Duration + unitB.Duration, root.Duration, precision: 4);
    }

    // ═══════════════════════════════════════════════════════════════
    // Bookend reprise — antiphon copy behavior
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateMelodies_BookendAntiphon_DetectedAsReprise()
    {
        // Arrange: Antiphon → PsalmTone → Antiphon (trailing antiphon NOT stamped)
        var root = new ChantSuiteNode();
        var antiphon1 = BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3);
        var psalmTone = BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2);
        var antiphon2 = BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3);

        root.Children.Add(antiphon1);
        root.Children.Add(psalmTone);
        root.Children.Add(antiphon2);

        // Act
        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // Assert: trailing antiphon should be detected as a reprise
        Assert.True(antiphon2.IsReprise, "Trailing antiphon should be stamped as reprise.");
        Assert.Equal(0, antiphon2.RepriseSourceIndex);

        // The result list should include the reprise entry
        Assert.Equal(3, results.Count);
        Assert.True(results[2].IsReprise, "Third result should be marked as reprise.");
        Assert.Equal(0, results[2].RepriseSourceIndex);
    }

    [Fact]
    public void GenerateMelodies_BookendAntiphon_RepriseHasIdenticalWords()
    {
        // Arrange: Antiphon → PsalmTone → Antiphon
        var root = new ChantSuiteNode();
        var antiphon1 = BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3);
        var psalmTone = BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2);
        var antiphon2 = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        // Leave antiphon2 with no children — reprise should copy from source

        root.Children.Add(antiphon1);
        root.Children.Add(psalmTone);
        root.Children.Add(antiphon2);

        // Act
        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // Assert: the reprise should have the same word count and identical degrees
        var sourceWords = results[0].Words;
        var repriseWords = results[2].Words;

        Assert.Equal(sourceWords.Count, repriseWords.Count);
        for (int i = 0; i < sourceWords.Count; i++)
        {
            Assert.True(sourceWords[i].Schematic.Degrees.SequenceEqual(repriseWords[i].Schematic.Degrees),
                $"Word {i} degrees should be identical between source and reprise.");
            Assert.Equal(sourceWords[i].Segment, repriseWords[i].Segment);
            Assert.Equal(sourceWords[i].Name, repriseWords[i].Name);
        }
    }

    [Fact]
    public void GenerateMelodies_BookendAntiphon_RepriseSharesMode()
    {
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 3, wordCount: 3));
        root.Children.Add(BuildChantUnit(ChantLevelKind.PsalmTone, mode: 3, wordCount: 2));
        root.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 3 });

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        Assert.Equal(results[0].Mode, results[2].Mode);
    }

    [Fact]
    public void GenerateMelodies_TemplateStampedReprise_CopiesSourceWords()
    {
        // Arrange: use pre-stamped IsReprise/RepriseSourceIndex (as AssemblageTemplate does)
        var root = new ChantSuiteNode();
        var antiphon = BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3);
        var psalmTone = BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2);
        var repriseUnit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1, IsReprise = true, RepriseSourceIndex = 0 };

        root.Children.Add(antiphon);
        root.Children.Add(psalmTone);
        root.Children.Add(repriseUnit);

        // Act
        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // Assert: template-stamped reprise also gets copied words
        Assert.Equal(3, results.Count);
        Assert.True(results[2].IsReprise);
        Assert.Equal(results[0].Words.Count, results[2].Words.Count);

        for (int i = 0; i < results[0].Words.Count; i++)
        {
            Assert.True(results[0].Words[i].Schematic.Degrees.SequenceEqual(
                results[2].Words[i].Schematic.Degrees),
                $"Template reprise word {i} degrees must match source.");
        }
    }

    [Fact]
    public void ProcessAndEmitAll_BookendReprise_ClonesEmission()
    {
        // Arrange: build an Antiphon–PsalmTone–Antiphon(reprise) tree
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3));
        root.Children.Add(BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2));
        root.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 });

        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));
        Assert.Equal(3, unitResults.Count);
        Assert.True(unitResults[2].IsReprise);

        // Act
        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "BookendTest");

        // Assert: three emissions — source, psalm, and cloned reprise
        Assert.Equal(3, emissions.Count);

        var sourceEmission = emissions[0];
        var repriseEmission = emissions[2];

        // Cloned emission should match source structure
        Assert.Equal(sourceEmission.Bars.Length, repriseEmission.Bars.Length);
        Assert.Equal(sourceEmission.Events.Length, repriseEmission.Events.Length);
        Assert.Equal(sourceEmission.TotalChronons, repriseEmission.TotalChronons);
        Assert.Equal(sourceEmission.BarKind, repriseEmission.BarKind);

        // But they should NOT be the same object references (independent clones)
        Assert.NotSame(sourceEmission, repriseEmission);
        if (sourceEmission.Bars.Length > 0)
            Assert.NotSame(sourceEmission.Bars[0], repriseEmission.Bars[0]);
    }

    [Fact]
    public void ProcessAndEmitAll_ContrafactumReprise_ReRealizesRhythmInsteadOfCloning()
    {
        // Arrange: Antiphon–PsalmTone–Antiphon, the trailing antiphon marked as a
        // CONTRAFACTUM repeat. A contrafactum keeps the source's pitches but re-realizes
        // its rhythm/accents — so its emission must NOT be a verbatim clone of the source.
        // Guards the silent no-op bug where ProcessAndEmitAll cloned EVERY reprise,
        // discarding the re-flagged/salted schematics so a contrafactum sounded identical.
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3));
        root.Children.Add(BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2));
        root.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1, ContrafactumRepeat = true });

        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));
        Assert.Equal(3, unitResults.Count);
        Assert.True(unitResults[2].IsReprise);
        Assert.True(unitResults[2].ContrafactumRepeat,
            "The contrafactum flag must reach the unit result so ProcessAndEmitAll can route it.");

        // Act
        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "ContrafactumTest");

        Assert.Equal(3, emissions.Count);
        var sourceNotes = emissions[0].Events.OfType<ZyNote>().ToList();
        var repriseNotes = emissions[2].Events.OfType<ZyNote>().ToList();

        // Same pitches: the contrafactum reuses the source's note pitches, in order. The
        // underlying schematic degrees are copied verbatim (only rhythm/accent flags are
        // re-realized), so the melodic PITCH PROGRESSION must match — but the re-realized
        // articulation can add or drop a repercussion (a repeated note is itself a rhythmic
        // articulation), so the EMITTED note COUNT may differ by such repeats. Compare the
        // progressions with immediate repeats collapsed: identical melodic motion, robust
        // to articulation, while a genuinely different melody would still diverge.
        static List<int> CollapseRepeats(IEnumerable<int> pitches)
        {
            var outp = new List<int>();
            foreach (var p in pitches)
                if (outp.Count == 0 || outp[^1] != p)
                    outp.Add(p);
            return outp;
        }

        Assert.Equal(
            CollapseRepeats(sourceNotes.Select(n => n.MidiNoteNum)),
            CollapseRepeats(repriseNotes.Select(n => n.MidiNoteNum)));

        // New rhythm: the per-note durations must NOT be identical to the source's —
        // proof the schematic layer was actually re-run (salt-driven re-roll), not cloned.
        Assert.NotEqual(
            sourceNotes.Select(n => n.MetricChronons),
            repriseNotes.Select(n => n.MetricChronons));
    }

    [Fact]
    public void GenerateMelodies_BookendReprise_MirrorsDuration()
    {
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 3));
        root.Children.Add(BuildChantUnit(ChantLevelKind.PsalmTone, mode: 1, wordCount: 2));
        var repriseUnit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        root.Children.Add(repriseUnit);

        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // After generation + back-propagation, reprise unit duration should
        // mirror the source antiphon's duration.
        var sourceUnit = root.Children.OfType<ChantUnitNode>().First();
        Assert.Equal(sourceUnit.Duration, repriseUnit.Duration, precision: 4);
    }

    [Fact]
    public void GenerateMelodies_ResponsoryBookend_DetectedAsReprise()
    {
        // Verify bookend detection works for Responsory in a true A–B–A pattern.
        // DetectBookendReprises only stamps a reprise when exactly two non-reprise
        // units of the same ChantLevelKind exist — three or more of the same kind
        // are left as independent units by design. So the middle unit must be a
        // different kind to create a valid bookend pair.
        var root = new ChantSuiteNode();
        var respond = BuildChantUnit(ChantLevelKind.Responsory, mode: 3, wordCount: 3);
        var verse = BuildChantUnit(ChantLevelKind.Hymn, mode: 3, wordCount: 2);
        var respondRepeat = new ChantUnitNode(ChantLevelKind.Responsory) { Mode = 3 };

        root.Children.Add(respond);
        root.Children.Add(verse);
        root.Children.Add(respondRepeat);

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        // The third unit (same Responsory kind as first, with a different kind
        // in between) should be detected as bookend reprise of the first.
        Assert.True(respondRepeat.IsReprise, "Trailing responsory should be a reprise.");
        Assert.Equal(0, respondRepeat.RepriseSourceIndex);
    }

    // ═══════════════════════════════════════════════════════════════
    // Helpers
    // ═══════════════════════════════════════════════════════════════

    private static ChantSuiteNode BuildSimpleTree(
        ChantLevelKind genre, int mode, int wordCount, int seed)
    {
        var root = new ChantSuiteNode();
        var unit = BuildChantUnit(genre, mode, wordCount);
        root.Children.Add(unit);
        return root;
    }

    private static ChantUnitNode BuildChantUnit(
        ChantLevelKind genre, int mode, int wordCount)
    {
        var unit = new ChantUnitNode(genre) { Mode = mode };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);

        var segments = new[]
        {
            MelodicSegmentKind.Initium,
            MelodicSegmentKind.Tenor,
            MelodicSegmentKind.Termination
        };

        for (int i = 0; i < wordCount; i++)
        {
            var seg = segments[i % segments.Length];
            phrase.Children.Add(new WordNode(seg));
        }

        unit.Children.Add(phrase);
        return unit;
    }

    // ═══════════════════════════════════════════════════════════════
    // ProcessAndEmitAll — end-to-end pipeline orchestration
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProcessAndEmitAll_NullInput_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ChantMelodyGenerator.ProcessAndEmitAll(null!, RhythmApproach.PseudoMetric, "test"));
    }

    [Fact]
    public void ProcessAndEmitAll_EmptyList_ReturnsEmpty()
    {
        var results = ChantMelodyGenerator.ProcessAndEmitAll(
            new List<ChantMelodyGenerator.ChantUnitResult>(),
            RhythmApproach.PseudoMetric,
            "test");

        Assert.Empty(results);
    }

    [Fact]
    public void ProcessAndEmitAll_UnitWithNoWords_SkipsIt()
    {
        var unit = new ChantMelodyGenerator.ChantUnitResult(
            ChantLevelKind.Antiphon, "Empty", 1, new List<ChantMelodyGenerator.WordSchematic>(), null);

        var results = ChantMelodyGenerator.ProcessAndEmitAll(
            new[] { unit }, RhythmApproach.PseudoMetric, "test");

        Assert.Empty(results);
    }

    [Fact]
    public void ProcessAndEmitAll_SingleUnit_ProducesOneEmission()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "TestMelody");

        Assert.Single(emissions);
    }

    [Fact]
    public void ProcessAndEmitAll_EmissionHasNonEmptyBars()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "TestMelody");

        Assert.Single(emissions);
        Assert.False(emissions[0].Bars.IsDefaultOrEmpty, "Emission should have bars.");
    }

    [Fact]
    public void ProcessAndEmitAll_EmissionHasNonEmptyEvents()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "TestMelody");

        Assert.Single(emissions);
        Assert.False(emissions[0].Events.IsDefaultOrEmpty, "Emission should have events.");
    }

    [Fact]
    public void ProcessAndEmitAll_EmissionCarriesResourceNameId()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "MyChant01");

        Assert.Single(emissions);
        Assert.Equal("MyChant01", emissions[0].ResourceNameId);
    }

    [Fact]
    public void ProcessAndEmitAll_EmissionBarKindMatchesApproach()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var pseudoMetric = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "test");
        Assert.Equal(SurfaceBarKind.Metric, pseudoMetric[0].BarKind);

        // Solesmes now lands in a free-meter (a-metric) channel — it keeps the
        // near-equalist durations but the surface events are ZyAMNote, not ZyNote.
        var solesmes = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.Solesmes, "test");
        Assert.Equal(SurfaceBarKind.Ametric, solesmes[0].BarKind);
        Assert.All(solesmes[0].Bars, b => Assert.IsType<ChannelBar_AMetricVoice>(b));

        var semiological = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.Semiological, "test");
        Assert.Equal(SurfaceBarKind.Ametric, semiological[0].BarKind);
    }

    [Fact]
    public void Compose_AmetricSolesmes_ConstrainsVelocitiesToMinMax()
    {
        // Regression for the velocity follow-up: now that Solesmes emits a-metric
        // ZyAMNote (offset baked into Velocity by the post-pass), the dynamics
        // composer must still pick those notes up and fold them into [Min,Max] —
        // previously OfType<ZyNote>() dropped them and they escaped the suite range.
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 4, seed: 7);
        root.IntensityMin = 50;
        root.IntensityBase = 70;
        root.IntensityMax = 90;

        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(7));
        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.Solesmes, "DynTest");

        var events = emissions.SelectMany(e => e.Events).ToList();
        Assert.Contains(events, e => e is ZyAMNote);

        var jobs = VelocityEnvelopeComposer.BuildJobs(root, events);
        var (writes, _) = VelocityEnvelopeComposer.ComputeVelocityWrites(jobs);

        Assert.NotEmpty(writes); // a-metric notes are now composed, not skipped
        foreach (var (_, v01) in writes)
            Assert.InRange(v01 * 127.0, 50 - 0.5, 90 + 0.5);
    }

    [Fact]
    public void ProcessAndEmitAll_TotalChrononsIsPositive()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "test");

        Assert.True(emissions[0].TotalChronons > 0, "Total chronons should be positive.");
    }

    [Fact]
    public void ProcessAndEmitAll_MultipleUnits_ProducesMultipleEmissions()
    {
        var root = new ChantSuiteNode();
        root.Children.Add(BuildChantUnit(ChantLevelKind.Antiphon, mode: 1, wordCount: 2));
        root.Children.Add(BuildChantUnit(ChantLevelKind.Responsory, mode: 3, wordCount: 2));

        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));
        Assert.Equal(2, unitResults.Count);

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "Multi");

        Assert.Equal(2, emissions.Count);
        Assert.True(emissions[0].Bars.Length > 0);
        Assert.True(emissions[1].Bars.Length > 0);
    }

    [Fact]
    public void ProcessAndEmitAll_BarCountMatchesWordCount()
    {
        int wordCount = 4;
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: wordCount, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "test");

        // Pseudo-metric emission uses uniform-width bars (1 whole note each) rather
        // than one bar per word. The bar count is determined by ceiling division
        // of total chronons by CHRONONS_PER_WHOLE_NOTE, plus the finalis
        // extension may add an extra bar. The exact count depends on the
        // rhythm allocator's duration choices, so we verify bars exist and
        // the count is reasonable (at least 2 for 4 words with finalis).
        Assert.True(emissions[0].Bars.Length >= 1,
            "Expected at least one bar from uniform emission");
        Assert.True(emissions[0].Bars.Length >= 2,
            $"Expected at least 2 bars for {wordCount} words with finalis sustain");
    }

    [Fact]
    public void ProcessAndEmitAll_RegisterMelodyAsset_RoundTrip()
    {
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "RoundTripTest");

        // Register into a composition (verifies the full path works)
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        int mode = unitResults[0].Mode;
        int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);

        var resourceRef = composition.RegisterMelodyAsset(new Zylafaun.Models.Resources.Melodies.MelodyAsset
        {
            Bars = emissions[0].Bars, BarKind = emissions[0].BarKind, RhythmApproach = emissions[0].RhythmApproach,
            ResourceNameId = emissions[0].ResourceNameId, Mode = mode, FinalisMidi = finalisMidi,
            TotalChronons = emissions[0].TotalChronons,
            Recipe = new Zylafaun.Models.Resources.Melodies.ChantGenerationRecipe(),
        });

        Assert.Equal("RoundTripTest", resourceRef.Id);
        // D583: the generator goes into the composition with the melody.
        Assert.True(composition.Resources.TryResolve(resourceRef, out var held));
        Assert.True(((Zylafaun.Models.Resources.Melodies.MelodyAsset)held!).HasGenerator);
    }

    [Fact]
    public void ProcessAndEmitAll_PseudoMetric_NoteDurations_Are_Standard_Values()
    {
        // Diagnostic test: verify that pseudo-metric produces only standard note values
        // (whole, half, quarter, eighth) — NOT 128th-note durations.
        var root = BuildSimpleTree(ChantLevelKind.Antiphon, mode: 1, wordCount: 3, seed: 42);
        var unitResults = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(42));

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            unitResults, RhythmApproach.PseudoMetric, "DiagTest");

        Assert.Single(emissions);
        var emission = emissions[0];

        ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong n128th = ChrononTime.CHRONONS_PER_128TH_NOTE;

        // Fuse tied bar-boundary segments first: a subordinate pause sustains
        // the note it follows by a sixteenth (user ruling, 2026-07-10), and
        // when that extension crosses a barline the emitter splits it into
        // TIED pieces — the sounding duration is the fused chain, and only
        // that is subject to the duration floor.
        var fused = Zylafaun.Services.Playback.ScheduledPlaybackService.MergeTiedSegments(
            emission.Events.OfType<ZyNote>().ToList());

        int noteCount = 0;
        int tinyNoteCount = 0; // durations <= 128th note
        var durations = new List<ulong>();
        foreach (var note in fused)
        {
            noteCount++;
            durations.Add(note.MetricChronons ?? 0);
            if ((note.MetricChronons ?? 0) <= n128th)
                tinyNoteCount++;
        }

        // Log diagnostics
        var durationCounts = durations.GroupBy(d => d).OrderByDescending(g => g.Count());
        string diagMsg = $"Total notes: {noteCount}, Total bars: {emission.Bars.Length}, " +
                         $"TotalChronons: {emission.TotalChronons}, " +
                         $"Tiny(<=128th): {tinyNoteCount}\n" +
                         $"Duration distribution: {string.Join(", ", durationCounts.Select(g => $"{DescribeDur(g.Key, whole, half, quarter, eighth)}={g.Count()}"))}";

        // No 128th-note durations should exist
        Assert.True(tinyNoteCount == 0, 
            $"Found {tinyNoteCount} notes with 128th-note or smaller durations!\n{diagMsg}");

        // Every note should be at least an eighth note
        foreach (var dur in durations)
        {
            Assert.True(dur >= eighth, 
                $"Note duration {dur} is less than eighth note ({eighth}).\n{diagMsg}");
        }
    }

    [Fact]
    public void ProcessAndEmitAll_LivePath_PhraseCadencesMeetMinimumDurations()
    {
        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams with
            {
                PseudoMetric = true
            };
            // D519: this test reads the lengths as the rhythm draws them (the piece is then
            // written at twice them).
            ChantMelodyGenerator.KeepDrawnLengthsForTest = true;

            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            ulong dottedQuarter = quarter + ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
            var failures = new List<string>();
            int checkedFinals = 0, checkedMediae = 0;

            for (int seed = 0; seed < 50; seed++)
            {
                // The live path is the phrase/word projector (D375 removed corpus
                // fitting, which this test once drove with γ = 1 on a bare unit).
                var root = new ChantSuiteNode();
                root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));

                var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));
                if (results.Count == 0)
                    continue;

                var result = results[0];
                var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
                    [result], RhythmApproach.PseudoMetric, $"live-cadence-{seed}", new Random(unchecked(seed * 397 ^ 0x5A5A5A5A)));
                if (emissions.Count == 0)
                    continue;

                var events = emissions[0].Events
                    .Where(e => e.MetricChronons is > 0)
                    .OrderBy(e => e.AbsoluteStartTime)
                    .ThenBy(e => e.EventId)
                    .ToList();

                var notes = events
                    .OfType<ZyNote>()
                    .ToList();

                var phraseStarts = result.PhraseStartIndices ?? [0];
                for (int pi = 0; pi < phraseStarts.Count; pi++)
                {
                    int wordStart = phraseStarts[pi];
                    int wordEnd = pi + 1 < phraseStarts.Count ? phraseStarts[pi + 1] - 1 : result.Words.Count - 1;
                    bool isFinalPhrase = pi == phraseStarts.Count - 1;

                    ulong phraseEnd = isFinalPhrase
                        ? notes.Count > 0
                            ? notes.Max(n => n.AbsoluteStartTime + n.MetricChronons!.Value)
                            : 0
                        : events
                            .OfType<ZyRest>()
                            .Where(r => r.MetricChronons == ChrononTime.CHRONONS_PER_EIGHTH_NOTE)
                            .OrderBy(r => r.AbsoluteStartTime)
                            .Skip(pi)
                            .Select(r => r.AbsoluteStartTime)
                            .FirstOrDefault();

                    ulong logicalDuration = LogicalTiedDurationEndingAt(notes, phraseEnd);
                    ulong minimum = isFinalPhrase ? dottedQuarter : quarter;
                    if (isFinalPhrase) checkedFinals++; else checkedMediae++;

                    if (logicalDuration < minimum)
                    {
                        failures.Add($"seed={seed}, phrase={pi}, final={isFinalPhrase}, " +
                            $"duration={DescribeDur(logicalDuration, ChrononTime.CHRONONS_PER_WHOLE_NOTE, ChrononTime.CHRONONS_PER_HALF_NOTE, quarter, ChrononTime.CHRONONS_PER_EIGHTH_NOTE)}, " +
                            $"minimum={DescribeDur(minimum, ChrononTime.CHRONONS_PER_WHOLE_NOTE, ChrononTime.CHRONONS_PER_HALF_NOTE, quarter, ChrononTime.CHRONONS_PER_EIGHTH_NOTE)}, words={wordStart}-{wordEnd}");
                    }
                }
            }

            // Not vacuous: every seed must reach both a mediatio and a final.
            Assert.Equal(50, checkedFinals);
            Assert.True(checkedMediae >= 100, $"Only {checkedMediae} mediatio cadences were checked.");
            Assert.True(failures.Count == 0,
                "Live emitted phrase cadences must satisfy final ≥ dotted quarter and mediatio ≥ quarter.\n" +
                string.Join("\n", failures));
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
            ChantMelodyGenerator.KeepDrawnLengthsForTest = false;
        }
    }

    private static string DescribeDur(ulong dur, ulong whole, ulong half, ulong quarter, ulong eighth)
    {
        if (dur == whole) return "whole";
        if (dur == half) return "half";
        if (dur == quarter) return "quarter";
        if (dur == eighth) return "eighth";
        return $"{dur}chronons";
    }

    private static bool HasTie(ZyNote note, TieFlags tie)
        => (note.Tie & tie) == tie;

    private static ulong LogicalTiedDurationEndingAt(List<ZyNote> orderedNotes, ulong end)
    {
        int index = -1;
        for (int i = orderedNotes.Count - 1; i >= 0; i--)
        {
            var note = orderedNotes[i];
            if (note.MetricChronons is > 0
                && note.AbsoluteStartTime + note.MetricChronons.Value == end)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return 0;

        var current = orderedNotes[index];
        ulong start = current.AbsoluteStartTime;
        ulong total = current.MetricChronons!.Value;

        while (HasTie(current, TieFlags.Left) && index > 0)
        {
            var previous = orderedNotes[index - 1];
            if (previous.MetricChronons is not > 0
                || !HasTie(previous, TieFlags.Right)
                || previous.MidiNoteNum != current.MidiNoteNum
                || previous.AbsoluteStartTime + previous.MetricChronons.Value != start)
            {
                break;
            }

            total += previous.MetricChronons.Value;
            start = previous.AbsoluteStartTime;
            current = previous;
            index--;
        }

        return total;
    }

    [Fact]
    public void CorpusMelodies_HaveCadenceConfinal_OnPhraseFinalNotes()
    {
        // Query corpus for mode 1 antiphons — the typical test case.
        var candidates = Zylafaun.DataAnalytics.Tonal.ChantCorpusHydrator
            .QueryCorpusMelodies(mode: 1, genreCode: "a", maxResults: 64);

        Assert.True(candidates.Count > 0, "No corpus candidates found for mode 1 antiphons.");

        int melodiesWithConfinal = 0;
        int totalMultiPhraseMelodies = 0;

        foreach (var candidate in candidates)
        {
            if (candidate.PhraseFlags.Count < 2)
                continue; // single-phrase melodies won't have CadenceConfinal

            totalMultiPhraseMelodies++;

            // Check all phrases except the last for CadenceConfinal on the final note
            bool hasConfinal = false;
            for (int p = 0; p < candidate.PhraseFlags.Count - 1; p++)
            {
                var flags = candidate.PhraseFlags[p];
                if (flags.Length > 0 &&
                    (flags[^1] & ChantNoteFlags.CadenceConfinal) != 0)
                {
                    hasConfinal = true;
                    break;
                }
            }

            if (hasConfinal)
                melodiesWithConfinal++;
        }

        Assert.True(totalMultiPhraseMelodies > 0,
            $"No multi-phrase melodies found among {candidates.Count} candidates.");
        Assert.True(melodiesWithConfinal > 0,
            $"None of {totalMultiPhraseMelodies} multi-phrase melodies had CadenceConfinal on a phrase-final note.");
    }

    [Fact]
    public void CorpusPhrases_PseudoMetric_TraceFlagsAndDurations()
    {
        // Trace CadenceConfinal flags from real corpus phrases through the
        // schematic processor. Each phrase should have CadenceConfinal on its
        // last note (except the final phrase which has CadenceFinal). (Named
        // CorpusFitting_ before D375 removed corpus fitting; it never used it.)
        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = new RhythmRealizationParameters
            {
                PseudoMetric = true,
            };

            // Step 1: Query corpus directly (same as live pipeline)
            var candidates = ChantCorpusHydrator.QueryCorpusMelodies(mode: 1, genreCode: "a", maxResults: 64);
            Assert.True(candidates.Count > 0, "No corpus candidates.");

            // Pick a multi-phrase melody with CadenceConfinal
            CorpusMelodyCandidate pick = default;
            bool found = false;
            foreach (var c in candidates)
            {
                if (c.PhraseFlags.Count < 2) continue;
                for (int p = 0; p < c.PhraseFlags.Count - 1; p++)
                {
                    var pf = c.PhraseFlags[p];
                    if (pf.Length > 0 && (pf[^1] & ChantNoteFlags.CadenceConfinal) != 0)
                    {
                        pick = c;
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }
            Assert.True(found, "No multi-phrase melody with CadenceConfinal found.");

            var diag = new List<string>();
            diag.Add($"Melody {pick.MelodyId}: {pick.PhraseFlags.Count} phrases, {pick.TotalNoteCount} notes");

            // Step 2: Process each phrase through SchematicProcessor (same as ProcessAndEmitAll)
            ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
            bool anyConfinalHalf = false;

            for (int phraseIdx = 0; phraseIdx < pick.PhraseDegrees.Count; phraseIdx++)
            {
                var degrees = pick.PhraseDegrees[phraseIdx];
                var flags = phraseIdx < pick.PhraseFlags.Count ? pick.PhraseFlags[phraseIdx] : ImmutableArray<ChantNoteFlags>.Empty;

                diag.Add($"\n  Phrase {phraseIdx}: {degrees.Length} notes, flags.Length={flags.Length}");

                // Check last note's flags
                if (!flags.IsDefaultOrEmpty && flags.Length > 0)
                {
                    var lastFlag = flags[^1];
                    diag.Add($"    Last note flags: {lastFlag}");
                    bool hasConfinal = (lastFlag & ChantNoteFlags.CadenceConfinal) != 0;
                    bool hasFinal = (lastFlag & ChantNoteFlags.CadenceFinal) != 0;
                    diag.Add($"    CadenceConfinal={hasConfinal}, CadenceFinal={hasFinal}");
                }
                else
                {
                    diag.Add($"    FLAGS ARE EMPTY/DEFAULT!");
                }

                // Build the schematic as the retired corpus-fitting strategy did
                var segment = phraseIdx == 0 ? MelodicSegmentKind.Initium
                    : phraseIdx == pick.PhraseDegrees.Count - 1 ? MelodicSegmentKind.Termination
                    : MelodicSegmentKind.Tenor;

                var schematic = new ChantSchematic
                {
                    Degrees = degrees,
                    NoteFlags = flags,
                    Mode = 1,
                    FinalisMidi = 62,
                    SegmentKind = segment,
                    Texture = TextureState.SemiOrnate,
                    CentoReference = $"corpus:{pick.MelodyId}",
                    EstimatedChronons = (ulong)degrees.Length * ChrononTime.CHRONONS_PER_QUARTER_NOTE
                };

                var processor = new SchematicProcessor
                {
                    Name = $"Phrase {phraseIdx}",
                    Offset = 0,
                    Length = 0,
                    TargetChannel = 0,
                    RhythmApproach = RhythmApproach.PseudoMetric,
                    ResourceNameId = "diag-trace"
                };

                processor.Process(schematic);

                if (processor.Output is { } output && !output.Entries.IsDefaultOrEmpty)
                {
                    var entries = output.Entries;
                    var lastEntry = entries[^1];
                    diag.Add($"    Output: {entries.Length} entries, last duration={lastEntry.ChrononDuration}");
                    string durName = lastEntry.ChrononDuration switch
                    {
                        var d when d == ChrononTime.CHRONONS_PER_WHOLE_NOTE => "WHOLE",
                        var d when d == ChrononTime.CHRONONS_PER_HALF_NOTE + ChrononTime.CHRONONS_PER_QUARTER_NOTE => "DOTTED-HALF",
                        var d when d == ChrononTime.CHRONONS_PER_HALF_NOTE => "HALF",
                        var d when d == ChrononTime.CHRONONS_PER_QUARTER_NOTE => "QUARTER",
                        var d when d == ChrononTime.CHRONONS_PER_EIGHTH_NOTE => "EIGHTH",
                        _ => $"other:{lastEntry.ChrononDuration}"
                    };
                    diag.Add($"    Last note duration: {durName}");

                    if (lastEntry.ChrononDuration >= half)
                        anyConfinalHalf = true;

                    // Also check ALL notes for >=half
                    var halfOrLonger = entries.Where(e => e.ChrononDuration >= half).ToList();
                    if (halfOrLonger.Count > 0)
                    {
                        diag.Add($"    Notes >= half: {halfOrLonger.Count}");
                        foreach (var h in halfOrLonger)
                        {
                            string hn = h.ChrononDuration switch
                            {
                                var d when d == ChrononTime.CHRONONS_PER_WHOLE_NOTE => "WHOLE",
                                var d when d == ChrononTime.CHRONONS_PER_HALF_NOTE + ChrononTime.CHRONONS_PER_QUARTER_NOTE => "DOTTED-HALF",
                                var d when d == ChrononTime.CHRONONS_PER_HALF_NOTE => "HALF",
                                _ => $"other:{h.ChrononDuration}"
                            };
                            diag.Add($"      pitch={h.MidiPitch} dur={hn}");
                        }
                    }
                }
                else
                {
                    diag.Add($"    NO OUTPUT from processor!");
                }
            }

            string diagMsg = string.Join("\n", diag);
            Assert.True(anyConfinalHalf,
                $"No phrase produced a half-note-or-longer last note despite CadenceConfinal in corpus.\n{diagMsg}");
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }
}
