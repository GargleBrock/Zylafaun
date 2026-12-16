using System.Collections.Immutable;
using System;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class PseudoMetricRhythmAllocatorTests : IDisposable
{
    private const ulong Budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    // PseudoMetricRhythmAllocator.Parameters is a static mutable global. xunit
    // creates a fresh instance of this class per test and runs different test
    // classes in parallel. Without save+restore here, the constructor's mutation
    // to Neutral leaks into any concurrently-running test in another class that
    // happens to read Parameters — producing nondeterministic pass/fail and
    // test-discovery count variability. Save the caller's value in the
    // constructor (before mutating) and restore in Dispose so this class is a
    // good steward of the shared global.
    private readonly RhythmRealizationParameters _savedParameters;

    public PseudoMetricRhythmAllocatorTests()
    {
        _savedParameters = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral;
    }

    public void Dispose()
    {
        PseudoMetricRhythmAllocator.Parameters = _savedParameters;
    }

    // ═══════════════════════════════════════════════════════════════
    // Decision Matrix — individual rule verification
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Default_NoFlags_All_Normal()
    {
        // No NoteFlags → every note gets Normal (1.0)
        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            [], 4, TextureState.SemiOrnate);

        Assert.Equal(4, m.Length);
        Assert.All(m, v => Assert.Equal(1.0, v));
    }

    [Fact]
    public void Rule1_CadenceFinal_Gets_MoraVocisLong()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.CadenceFinal);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[1]);
    }

    [Fact]
    public void Rule2_CadenceConfinal_Gets_Long()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.CadenceConfinal);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[1]);
    }

    [Fact]
    public void Rule3_Quilisma_Gets_Short()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.Quilisma,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[1]);
    }

    [Fact]
    public void Rule4_AccentWord_Gets_Long()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[0]);
    }

    [Fact]
    public void Rule5_StartOfSyllable_Gets_Normal()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfSyllable | ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(1.0, m[1]);
    }

    [Fact]
    public void Rule6_Liquescent_Gets_Short()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.Liquescent);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[1]);
    }

    [Fact]
    public void Rule7_InternalNeumeNote_Gets_Short()
    {
        // Note without StartOfNeume flag → internal neume note → Short
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None); // internal neume note

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[1]);
    }

    [Fact]
    public void Rule8_DefaultWithStartOfNeume_Gets_Normal()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(1.0, m[0]);
        Assert.Equal(1.0, m[1]);
    }

    [Fact]
    public void Priority_CadenceFinal_Beats_AccentWord()
    {
        // CadenceFinal (P1) should win over AccentWord (P4)
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord | ChantNoteFlags.CadenceFinal);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 1, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[0]);
    }

    // ═══════════════════════════════════════════════════════════════
    // Quilisma preparation rule (Section 3A)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Quilisma_Forces_Preceding_Note_To_Long()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,       // preceding note
            ChantNoteFlags.Quilisma,           // quilisma itself
            ChantNoteFlags.StartOfNeume);      // goal note

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[0]); // preparation: forced to Long
        Assert.Equal(0.5, m[1]); // quilisma: Short
        Assert.Equal(1.0, m[2]); // goal note: Normal
    }

    [Fact]
    public void Quilisma_AtFirstNote_NoExceptionOnPreceding()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.Quilisma,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[0]); // quilisma: Short (no preceding to force)
        Assert.Equal(1.0, m[1]); // goal note: Normal
    }

    // ═══════════════════════════════════════════════════════════════
    // Prosodic cadence logic (Section 3B)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Spondaic_Ending_AccentWord_Then_CadenceFinal()
    {
        // "A-men" pattern: AccentWord immediately followed by CadenceFinal
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[1]); // accent: Long
        Assert.Equal(2.0, m[2]); // final: Long (mora vocis)
    }

    [Fact]
    public void Dactylic_Ending_AccentWord_Unstressed_CadenceFinal()
    {
        // "Do-mi-nus" pattern: AccentWord, unstressed, CadenceFinal
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,  // unstressed
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 4, TextureState.SemiOrnate);

        Assert.Equal(2.0, m[1]); // accent: Long
        Assert.Equal(0.5, m[2]); // unstressed: Short (diamond)
        Assert.Equal(2.0, m[3]); // final: Long (mora vocis)
    }

    // ═══════════════════════════════════════════════════════════════
    // Texture-based overrides (Section 5)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Recitative_Inhibits_InternalNeumeRule()
    {
        // Internal neume note in Recitative should get Normal (1.0), not Short
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None, // internal neume note
            ChantNoteFlags.None);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.Recitative);

        // All get Normal in recitative (Rule 7 inhibited → falls to Rule 8)
        Assert.Equal(1.0, m[1]);
        Assert.Equal(1.0, m[2]);
    }

    [Fact]
    public void Ornate_MelodyPeak_Default_Gets_Normal()
    {
        // MelodyPeak at a note that would otherwise reach the default → Normal
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.MelodyPeak);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.Ornate);

        Assert.Equal(1.0, m[1]);
    }

    [Fact]
    public void SemiOrnate_InternalNeumeNote_Still_Short()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None); // internal neume note

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 2, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[1]);
    }

    // ═══════════════════════════════════════════════════════════════
    // Global temporal scaling (Section 4)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Allocate_Sums_Exactly_To_Budget()
    {
        // With PseudoMetric=false, durations sum to the budget.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            PseudoMetric = false
        };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var durations = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget);

        ulong sum = 0;
        foreach (var d in durations)
            sum += d;
        Assert.Equal(Budget, sum);
    }

    [Fact]
    public void Allocate_Proportions_Reflect_Multipliers()
    {
        // AccentWord=2.0, Normal=1.0, Short(internal)=0.5, CadenceFinal=4.0
        // Pseudo-metric: each category maps to a fixed chronon value
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None, // internal neume → 0.5
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var durations = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget);

        // In pseudo-metric, final grid snap keeps CadenceFinal on the half-note grid
        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, durations[3]);
        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, durations[0]);

        // Internal neume (0.5→eighth) should be exactly half of Normal (1.0→quarter)
        Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, durations[2]);
        Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, durations[1]);
        double shortNormalRatio = (double)durations[2] / durations[1];
        Assert.Equal(0.5, shortNormalRatio);
    }

    [Fact]
    public void Allocate_SingleNote_Proportional_Gets_FullBudget()
    {
        // D481: only the proportional realization (Strict off), which shares a word's time
        // among its notes, gives a lone note its word's whole time.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with { PseudoMetric = false };
        var flags = ImmutableArray.Create(ChantNoteFlags.StartOfNeume);
        var durations = PseudoMetricRhythmAllocator.Allocate(
            flags, 1, TextureState.SemiOrnate, Budget);

        Assert.Single(durations);
        Assert.Equal(Budget, durations[0]);
    }

    [Fact]
    public void D481_AOneNoteWord_TakesAnOrdinaryNotesLength_NotTheWordsTime()
    {
        // His "1." (2026-11-09): a word of one note takes the length its rhythm gives any note
        // of its kind — in Pseudo-metric an eighth, like the notes around it; a cadence
        // note its cadence's floor — however much time the word was set aside.
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0,
        };
        var plain = ImmutableArray.Create(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfWord);
        Assert.Equal(new[] { eighth }, PseudoMetricRhythmAllocator.Allocate(plain, 1, TextureState.SemiOrnate, Budget));
        Assert.Equal(eighth, PseudoMetricRhythmAllocator.EstimatePseudoMetricChronons(plain, 1, TextureState.SemiOrnate));

        var mediatio = ImmutableArray.Create(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfWord
            | ChantNoteFlags.CadenceConfinal | ChantNoteFlags.CadenceTenor);
        Assert.Equal(new[] { quarter }, PseudoMetricRhythmAllocator.Allocate(mediatio, 1, TextureState.SemiOrnate, Budget));

        var final = ImmutableArray.Create(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfWord | ChantNoteFlags.CadenceFinal);
        Assert.Equal(new[] { quarter + eighth }, PseudoMetricRhythmAllocator.Allocate(final, 1, TextureState.SemiOrnate, Budget));

        // Free Metric draws a lone note as it draws any note: never the whole word's time.
        PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with { GradientRealization = 1.0 };
        var free = PseudoMetricRhythmAllocator.Allocate(plain, 1, TextureState.SemiOrnate, Budget);
        Assert.Single(free);
        Assert.True(free[0] < Budget && free[0] >= eighth, $"a Free Metric lone note is a drawn value, got {free[0] / (double)eighth} eighths");
    }

    [Fact]
    public void Allocate_ZeroBudget_Returns_Empty()
    {
        var flags = ImmutableArray.Create(ChantNoteFlags.StartOfNeume);
        var durations = PseudoMetricRhythmAllocator.Allocate(
            flags, 1, TextureState.SemiOrnate, 0);

        Assert.Empty(durations);
    }

    [Fact]
    public void Allocate_ZeroNotes_Returns_Empty()
    {
        var durations = PseudoMetricRhythmAllocator.Allocate(
            [], 0, TextureState.SemiOrnate, Budget);

        Assert.Empty(durations);
    }

    // ═══════════════════════════════════════════════════════════════
    // Integration: SchematicProcessor uses pseudo-metric allocator
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void SchematicProcessor_Uses_PseudoMetric_When_NoteFlags_Present()
    {
        // Degrees ending on 0 (finalis) to avoid NormalizeEndingToFinalis
        // adding bridge notes that exceed the NoteFlags array length.
        var noteFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var schematic = new ChantSchematic
        {
            Degrees = [0, 2, 3, 0],
            NoteFlags = noteFlags,
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Initium
        };

        var sp = new SchematicProcessor
        {
            Length = Budget,
            TargetChannel = 0
        };

        sp.Process(schematic);

        Assert.NotNull(sp.Output);
        Assert.Equal(4, sp.Output.Entries.Length);

        // Pseudo-metric: durations are fixed values, not budget-proportional.
        // AccentWord(half) + Normal(quarter) + Short(eighth) + CadenceFinal(half), and
        // then D434 (as amended): the whole word approaches its cadence, so the quarter
        // and the eighth, shorter than the half before them, are raised to a half.
        // Final grid snap keeps all durations on the pseudo-metric grid.
        ulong expectedSum = 4 * ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong sum = 0;
        foreach (var e in sp.Output.Entries)
            sum += e.ChrononDuration;
        Assert.Equal(expectedSum, sum);

        // CadenceFinal note should be at least as long as any other note.
        // After grid snapping, AccentWord and CadenceFinal are both half notes,
        // so we verify CadenceFinal equals the maximum duration.
        ulong maxDuration = 0;
        for (int i = 0; i < sp.Output.Entries.Length; i++)
        {
            if (sp.Output.Entries[i].ChrononDuration > maxDuration)
                maxDuration = sp.Output.Entries[i].ChrononDuration;
        }
        Assert.Equal(maxDuration, sp.Output.Entries[3].ChrononDuration);
    }

    [Fact]
    public void SchematicProcessor_Falls_Back_Without_NoteFlags()
    {
        // Degrees ending on 0 (finalis) to avoid NormalizeEndingToFinalis
        // adding bridge notes.
        var schematic = new ChantSchematic
        {
            Degrees = [0, 2, 3, 0],
            // No NoteFlags
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.Recitative,
            SegmentKind = MelodicSegmentKind.Tenor
        };

        var sp = new SchematicProcessor
        {
            Length = Budget,
            TargetChannel = 0
        };

        sp.Process(schematic);

        Assert.NotNull(sp.Output);
        Assert.Equal(4, sp.Output.Entries.Length);

        // Recitative without NoteFlags → uniform distribution
        ulong first = sp.Output.Entries[0].ChrononDuration;
        foreach (var e in sp.Output.Entries)
            Assert.Equal(first, e.ChrononDuration);
    }

    // ═══════════════════════════════════════════════════════════════
    // Bar-grid integrity — every metric pseudo-metric duration must be a
    // whole multiple of an eighth note, so notes tile bars without drift.
    // Regression for the "bar line misalignment" report: flag-less words
    // (proportional split) and single-note words (raw budget) used to emit
    // off-grid chronon durations, shoving every following note off the grid.
    // ═══════════════════════════════════════════════════════════════

    // An off-grid budget: deliberately NOT a whole multiple of an eighth note.
    private const ulong OffGridBudget = 3_000_000_000_000UL;

    [Fact]
    public void PseudoMetric_FlagLessWord_OffGridBudget_SnapsEveryDurationToEighthGrid()
    {
        Assert.NotEqual(0UL, OffGridBudget % ChrononTime.CHRONONS_PER_EIGHTH_NOTE); // precondition

        var schematic = new ChantSchematic
        {
            Degrees = [0, 2, 3, 0],
            // No NoteFlags → AllocateChronons proportional split (off-grid source).
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Initium
        };

        var sp = new SchematicProcessor { Length = OffGridBudget, TargetChannel = 0 };
        sp.Process(schematic);

        Assert.NotNull(sp.Output);
        foreach (var e in sp.Output.Entries)
            Assert.Equal(0UL, e.ChrononDuration % ChrononTime.CHRONONS_PER_EIGHTH_NOTE);
    }

    [Fact]
    public void PseudoMetric_SingleNoteWord_OffGridBudget_SnapsToEighthGrid()
    {
        var schematic = new ChantSchematic
        {
            Degrees = [0],                                       // single note on finalis
            NoteFlags = ImmutableArray.Create(ChantNoteFlags.StartOfNeume),
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Initium
        };

        var sp = new SchematicProcessor { Length = OffGridBudget, TargetChannel = 0 };
        sp.Process(schematic);

        Assert.NotNull(sp.Output);
        Assert.Single(sp.Output.Entries);
        Assert.Equal(0UL, sp.Output.Entries[0].ChrononDuration % ChrononTime.CHRONONS_PER_EIGHTH_NOTE);
    }

    // ═══════════════════════════════════════════════════════════════
    // Liquescence (Section 3C)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Liquescent_Always_Short()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.Liquescent,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.SemiOrnate);

        Assert.Equal(0.5, m[1]);
    }

    [Fact]
    public void Liquescent_Short_Even_In_Recitative()
    {
        // Liquescent is a Priority 6 rule — always 0.5 regardless of texture
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.Liquescent,
            ChantNoteFlags.StartOfNeume);

        var m = PseudoMetricRhythmAllocator.ComputeMultipliers(
            flags, 3, TextureState.Recitative);

        Assert.Equal(0.5, m[1]);
    }

    [Fact]
    public void TerminalConstraint_FinalNotShorterThanPenult_WhenEnabled()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnforceCadenceTerminalConstraint = true,
            FinalToPenultMinRatio = 1.2
        };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var d = PseudoMetricRhythmAllocator.Allocate(flags, 3, TextureState.SemiOrnate, Budget);

        Assert.True((double)d[2] / d[1] >= 1.2);
    }

    [Fact]
    public void CadenceApproachDominance_FinalBeatsPreviousThree_WhenEnabled()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            CadenceApproachDominanceScope = CadenceDominanceScope.FinalOnly
        };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var d = PseudoMetricRhythmAllocator.Allocate(flags, 5, TextureState.SemiOrnate, Budget);

        // In pseudo-metric, grid snap removes the +1 chronon that approach
        // dominance adds, so CadenceFinal ties rather than strictly exceeds.
        ulong maxApproach = Math.Max(d[1], Math.Max(d[2], d[3]));
        Assert.True(d[4] >= maxApproach);
    }

    [Fact]
    public void CadenceApproachDominance_ConfinalBeatsPreviousThree_WhenScopeIncludesMedial()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            CadenceApproachDominanceScope = CadenceDominanceScope.FinalAndMedial
        };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceConfinal,
            ChantNoteFlags.StartOfNeume);

        var d = PseudoMetricRhythmAllocator.Allocate(flags, 5, TextureState.SemiOrnate, Budget);

        // In pseudo-metric, grid snap removes the +1 chronon that approach
        // dominance adds, so CadenceConfinal ties rather than strictly exceeds.
        ulong maxApproach = Math.Max(d[0], Math.Max(d[1], d[2]));
        Assert.True(d[3] >= maxApproach);
    }

    [Fact]
    public void CadenceApproachDominance_FinalOnlyScope_DoesNotAdjustConfinal()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            CadenceApproachDominanceScope = CadenceDominanceScope.FinalOnly
        };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceConfinal,
            ChantNoteFlags.StartOfNeume);

        var d = PseudoMetricRhythmAllocator.Allocate(flags, 5, TextureState.SemiOrnate, Budget);

        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, d[1]);
        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, d[3]);
    }

    // ═══════════════════════════════════════════════════════════════
    // Pseudo-metric: fixed chronon values per note category
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void PseudoMetric_AllNormals_GetIdenticalQuarterNoteDuration()
    {
        // Four Normal notes (all StartOfNeume, no special flags) should each
        // get exactly CHRONONS_PER_QUARTER_NOTE regardless of budget.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume);

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget);

        Assert.Equal(4, d.Length);
        Assert.All(d, dur => Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, dur));
    }

    [Fact]
    public void PseudoMetric_SameCategory_IdenticalAcrossWordLengths()
    {
        // A Normal note in a 3-note word must have the same duration
        // as a Normal note in a 7-note word.
        var flags3 = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume);

        var flags7 = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume);

        var d3 = PseudoMetricRhythmAllocator.Allocate(
            flags3, 3, TextureState.SemiOrnate, Budget);
        var d7 = PseudoMetricRhythmAllocator.Allocate(
            flags7, 7, TextureState.SemiOrnate, Budget);

        // Every Normal note gets the same fixed value regardless of word length
        Assert.Equal(d3[0], d7[0]);
        Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, d3[0]);
        Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, d7[4]);
    }

    [Fact]
    public void PseudoMetric_FixedValues_ExactChronons()
    {
        // Verify each multiplier category maps to the correct ChrononTime constant.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,   // Long → half
            ChantNoteFlags.StartOfNeume,                                // Normal → quarter
            ChantNoteFlags.None,                                        // Short (internal) → eighth
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal); // MoraVocis → half

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget);

        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, d[0]);
        Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, d[1]);
        Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, d[2]);
        // In pseudo-metric, final grid snap keeps CadenceFinal on the half-note grid
        Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, d[3]);
    }

    [Fact]
    public void PseudoMetric_BudgetIgnored()
    {
        // The budget parameter should not affect pseudo-metric durations.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume);

        var d1 = PseudoMetricRhythmAllocator.Allocate(
            flags, 2, TextureState.SemiOrnate, Budget);
        var d2 = PseudoMetricRhythmAllocator.Allocate(
            flags, 2, TextureState.SemiOrnate, Budget * 10);

        Assert.Equal(d1[0], d2[0]);
        Assert.Equal(d1[1], d2[1]);
    }

    [Fact]
    public void PseudoMetric_EstimateMatchesAllocate()
    {
        // EstimatePseudoMetricChronons should predict the exact sum
        // that Allocate produces.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.None,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var durations = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget);
        ulong allocatedSum = 0;
        foreach (var d in durations)
            allocatedSum += d;

        ulong estimated = PseudoMetricRhythmAllocator.EstimatePseudoMetricChronons(
            flags, 4, TextureState.SemiOrnate);

        Assert.Equal(allocatedSum, estimated);
    }

    // ═══════════════════════════════════════════════════════════════
    // Apex-agogic rule (ISS-059): the first note of a REPEATED up-arch
    // apex must not be shorter than the note that approached it.
    // ═══════════════════════════════════════════════════════════════

    private const ChantNoteFlags Neume = ChantNoteFlags.StartOfNeume;

    [Fact]
    public void ApexAgogic_RepeatedStructuralApex_LengthenedToApproach()
    {
        // F A A G (mode 1 degrees 2 4 4 3): the line rises into a REPEATED apex on
        // A — the modal tenor, a structural tone. The approach F is accented (Long =
        // half); the first apex A defaults to Normal (quarter). The rule lengthens
        // the first apex to at least the approach.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | Neume | ChantNoteFlags.AccentWord, // approach: Long
            Neume,   // apex, first sounding: Normal
            Neume,   // apex, repeated
            Neume);  // falls away
        var degrees = ImmutableArray.Create(2, 4, 4, 3);

        var dur = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget, forceProportional: false, degrees, mode: 1);

        Assert.True(dur[1] >= dur[0],
            $"structural apex first note {dur[1]} should be >= its approach {dur[0]}");
    }

    [Fact]
    public void ApexAgogic_NoMode_IsBackwardCompatibleNoOp()
    {
        // The same shape with mode 0 (unknown): the rule cannot resolve the
        // structural set, so it is a no-op and the clipped apex survives. This is
        // what keeps every existing caller that does not pass a mode unchanged.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | Neume | ChantNoteFlags.AccentWord,
            Neume, Neume, Neume);
        var degrees = ImmutableArray.Create(2, 4, 4, 3);

        var dur = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget, forceProportional: false, degrees, mode: 0);

        Assert.True(dur[1] < dur[0],
            $"with no mode the apex {dur[1]} is left shorter than its approach {dur[0]}");
    }

    [Fact]
    public void ApexAgogic_NonStructuralApex_LengthenedWhenExceptionDisabled()
    {
        // F G G E (degrees 2 3 3 1): a repeated apex on G — NOT a structural tone in
        // mode 1. With the rare-exception chance set to 0, a non-structural apex is
        // lengthened just like a structural one.
        PseudoMetricRhythmAllocator.Parameters =
            RhythmRealizationParameters.Neutral with { ApexAgogicNonStructuralShortChance = 0.0 };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | Neume | ChantNoteFlags.AccentWord,
            Neume, Neume, Neume);
        var degrees = ImmutableArray.Create(2, 3, 3, 1);

        var dur = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget, forceProportional: false, degrees, mode: 1);

        Assert.True(dur[1] >= dur[0],
            $"non-structural apex {dur[1]} should be lengthened to >= approach {dur[0]} when the exception is off");
    }

    [Fact]
    public void ApexAgogic_NonStructuralApex_MayStayShortWhenExceptionAlways()
    {
        // Same shape, but the rare-exception chance is 1.0 (always permit the short).
        // A non-structural apex may keep its shorter first note — the expressive
        // relaxation the structural apex never gets.
        PseudoMetricRhythmAllocator.Parameters =
            RhythmRealizationParameters.Neutral with { ApexAgogicNonStructuralShortChance = 1.0 };

        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | Neume | ChantNoteFlags.AccentWord,
            Neume, Neume, Neume);
        var degrees = ImmutableArray.Create(2, 3, 3, 1);

        var dur = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget, forceProportional: false, degrees, mode: 1);

        Assert.True(dur[1] < dur[0],
            $"non-structural apex {dur[1]} may stay shorter than approach {dur[0]} under the always-exception");
    }

    [Fact]
    public void ApexAgogic_ValleyBottom_IsNotLengthened()
    {
        // A F F G (degrees 4 2 2 3): a repeated VALLEY on F — the line DESCENDS into
        // it. The rule is apex-only; a short note at the bottom of an arch is valid,
        // so the valley's first note is left shorter than its (accented) approach.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | Neume | ChantNoteFlags.AccentWord,
            Neume, Neume, Neume);
        var degrees = ImmutableArray.Create(4, 2, 2, 3);

        var dur = PseudoMetricRhythmAllocator.Allocate(
            flags, 4, TextureState.SemiOrnate, Budget, forceProportional: false, degrees, mode: 1);

        Assert.True(dur[1] < dur[0],
            $"valley bottom {dur[1]} must stay shorter than its approach {dur[0]} — valleys are exempt");
    }

    // ═══════════════════════════════════════════════════════════════
    // Metered agogic gradient (the "compromise with Solesmes"): a gradual,
    // per-phrase eighth→quarter ramp realized in metered form. Every emitted
    // unit must stay on the eighth/quarter grid so bar lines never drift.
    // ═══════════════════════════════════════════════════════════════

    private static ImmutableArray<ChantNoteFlags> NeumeRun(int n)
    {
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        for (int i = 0; i < n; i++) b.Add(ChantNoteFlags.StartOfNeume);
        return b.MoveToImmutable();
    }

    [Fact]
    public void StrictGradient_VocabularyIsEighthQuarterOrHalf_OnGrid_NoSubEighth()
    {
        // Strict (GradientRealization = 0): the weighted draw covers {eighth, quarter,
        // half}. Every note is eighth-grid-aligned and never shorter than an eighth, and
        // no thirty-second/sixteenth ever appears (those belong to Free / the sprinkle).
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 0.0
        };

        var flags = NeumeRun(24);
        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 24, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        Assert.All(d, dur =>
        {
            Assert.True(dur >= eighth, $"no strict note may be shorter than an eighth; found {dur}");
            Assert.Equal(0UL, dur % eighth); // strictly on the eighth grid → no 32nds/16ths
        });
    }

    [Fact]
    public void Gradient_Extension_NoSubEighthNotes_AndStaysOnGrid()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0 // stepped extension
        };

        var flags = NeumeRun(40);
        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 40, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong thirtySecond = ChrononTime.CHRONONS_PER_32ND_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // (1) No note is ever shorter than an eighth — the 16ths/32nds appear ONLY as
        //     extensions, never as bare notes (the user's key constraint).
        Assert.All(d, dur => Assert.True(dur >= eighth,
            $"no gradient note may be shorter than an eighth; found {dur}"));
        Assert.DoesNotContain(sixteenth, d);
        Assert.DoesNotContain(thirtySecond, d);

        // (2) Vocabulary: eighth / quarter / half (the weighted draw), or an eighth or
        //     quarter lengthened by a 16th or a 32nd (the Free graduation).
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong[] allowed =
        {
            eighth, quarter, half,
            eighth + thirtySecond, eighth + sixteenth,   // eighth+32nd, dotted-eighth
            quarter + thirtySecond, quarter + sixteenth  // quarter+32nd, quarter+16th
        };
        Assert.All(d, dur => Assert.Contains(dur, allowed));

        // (3) Grid contract: the added short lengths sum so the word total lands on a
        //     whole eighth ("the final ends on a higher-order beat level").
        ulong sum = 0;
        foreach (var dur in d) sum += dur;
        Assert.Equal(0UL, sum % eighth);

        // (4) The stepped realization actually extended some notes (otherwise this is
        //     indistinguishable from plain intermix).
        Assert.Contains(d, dur => dur % eighth != 0);
    }

    [Fact]
    public void Gradient_ParameterizationBlendBelowOne_StaysOn32ndGrid()
    {
        // The ParameterizationBlend (toward flat recitation) interpolates with floats; a
        // value below 1.0 pushed notes off the grid — the studio showed asset "3" m18 as a
        // 27/40-quarter (5.4 thirty-seconds) under a 0.30 blend, glyph'd as a plain eighth.
        // Free Metric permits nothing finer than a 32nd, so every realized duration must
        // be a whole multiple of a 32nd note.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            PseudoMetric = true,
            EnableMeteredGradient = true,
            GradientRealization = 1.0,     // Free
            ParameterizationBlend = 0.30,  // the off-grid trigger (asset "3")
        };

        var flags = NeumeRun(40);
        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 40, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong thirtySecond = ChrononTime.CHRONONS_PER_32ND_NOTE;
        Assert.All(d, dur => Assert.True(dur % thirtySecond == 0,
            $"Free Metric duration {dur} is off the 1/32 grid " +
            $"({(double)dur / thirtySecond:F2} thirty-seconds)."));
    }

    [Fact]
    public void Gradient_CadenceFinal_IsAtLeastDottedQuarter()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0
        };

        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(8);
        for (int i = 0; i < 7; i++) b.Add(ChantNoteFlags.StartOfNeume);
        b.Add(ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);
        var flags = b.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 8, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong dottedQuarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        Assert.True(d[7] >= dottedQuarter,
            $"phrase final {d[7]} must be at least a dotted quarter ({dottedQuarter})");
    }

    [Fact]
    public void Gradient_IsDeterministic_ForSameInputs()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 0.7
        };

        var flags = NeumeRun(20);
        var d1 = PseudoMetricRhythmAllocator.Allocate(
            flags, 20, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0, phraseStart: 0.1, phraseEnd: 0.6);
        var d2 = PseudoMetricRhythmAllocator.Allocate(
            flags, 20, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0, phraseStart: 0.1, phraseEnd: 0.6);

        Assert.Equal(d1, d2);
    }

    // ═══════════════════════════════════════════════════════════════
    // Free Metric's note values: the weights as set, the same anywhere in the phrase
    // (the phrase ramp was removed by the D443 first amendment), and its graduations
    // in mid-phrase.
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void FreeMetric_DrawsTheSameValuesEarlyAndLate_NoRamp()
    {
        // An eighth-or-half palette at equal weights: with no ramp the first and last
        // thirds of a phrase draw halves about equally often.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 0.5,
            UsageWeightDuplex = 1.0,
            UsageWeightQuadruplex = 0.0,
            UsageWeightOctuplum = 1.0
        };

        int early = 0, late = 0;
        for (int s = 0; s < 40; s++)
        {
            var d = PseudoMetricRhythmAllocator.Allocate(
                NeumeRun(24 + s), 24 + s, TextureState.SemiOrnate, Budget,
                forceProportional: false, degrees: default, mode: 0,
                phraseStart: 0.0, phraseEnd: 1.0);
            int third = d.Length / 3;
            for (int i = 0; i < third; i++)
            {
                if (d[i] >= ChrononTime.CHRONONS_PER_HALF_NOTE) early++;
                if (d[d.Length - 2 - i] >= ChrononTime.CHRONONS_PER_HALF_NOTE) late++;
            }
        }
        Assert.True(early > 0 && late > 0);
        Assert.InRange((double)late / early, 0.6, 1.6);
    }

    [Fact]
    public void FreeMetric_GraduatesMidPhrase_NotAtTheEnds()
    {
        // Full graduation: the groups fall in the middle of the phrase; the first and last
        // notes stay plain eighths, quarters or halves.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0
        };

        var d = PseudoMetricRhythmAllocator.Allocate(
            NeumeRun(40), 40, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        bool Plain(ulong v) => v % ChrononTime.CHRONONS_PER_EIGHTH_NOTE == 0;
        Assert.True(Plain(d[0]));
        Assert.Contains(d.Skip(10).Take(20), v => !Plain(v));
    }

    [Fact]
    public void FreeMetric_IsAWeightedMix_NotAllEighths()
    {
        // Values come from the weights — explicitly NOT "all eighths". With quarter/half
        // in the palette, the run must contain a note longer than an eighth.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0
            // default weights: eighth 0.45, quarter 0.35, half 0.12
        };

        var d = PseudoMetricRhythmAllocator.Allocate(
            NeumeRun(30), 30, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        Assert.Contains(d, dur => dur > ChrononTime.CHRONONS_PER_EIGHTH_NOTE);
    }

    [Fact]
    public void StrictGradient_NeverProducesASixteenthOrThirtySecond_WhenSprinkleOff()
    {
        // The Strict constraint: no graduation (GradientRealization 0) and no sprinkle
        // ⇒ the floor is the eighth and nothing sub-eighth is ever emitted.
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 0.0,
            UsageWeightPrimum = 0.0
        };

        var d = PseudoMetricRhythmAllocator.Allocate(
            NeumeRun(40), 40, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        Assert.DoesNotContain(ChrononTime.CHRONONS_PER_32ND_NOTE, d);
        Assert.DoesNotContain(ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE, d);
    }

    [Fact]
    public void HalfWeight_ProducesHalfNotes_InTheGradient()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0,   // Free: half-weight gradient lives on the gradient path now
            UsageWeightDuplex = 0.2,
            UsageWeightQuadruplex = 0.2,
            UsageWeightOctuplum = 1.0   // strong half pull
        };

        var d = PseudoMetricRhythmAllocator.Allocate(
            NeumeRun(20), 20, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        Assert.Contains(ChrononTime.CHRONONS_PER_HALF_NOTE, d);
    }

    // ═══════════════════════════════════════════════════════════════
    // Duration Rates — sprinkled sixteenths (TempusPrimum) and whole-at-final
    // (TempusSedecuplum). These embellishments layer on the base durations.
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void DurationRates_SixteenthSprinkle_PreservesTotal_AndPairsWithDottedEighth()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,   // maximal sprinkle
            MinSixteenthSpacing = 2,
            UsageWeightSedecuplum = 0.0
        };

        // Internal-neume notes (no StartOfNeume) resolve to eighths, giving the
        // sprinkle adjacent eighth-pairs to convert.
        int n = 16;
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        for (int i = 0; i < n; i++) b.Add(ChantNoteFlags.None);
        var flags = b.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, n, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong dottedEighth = eighth + sixteenth;

        // Each dotted-eighth + sixteenth replaces two eighths, so the total — and
        // hence the bar grid — never moves.
        ulong sum = 0;
        foreach (var dur in d) sum += dur;
        Assert.Equal((ulong)n * eighth, sum);

        // A sixteenth was actually sprinkled in, and every sixteenth is the weak
        // half of a dotted-eighth + sixteenth pair.
        Assert.Contains(sixteenth, d);
        for (int i = 0; i < d.Length; i++)
            if (d[i] == sixteenth)
                Assert.True(i > 0 && d[i - 1] == dottedEighth,
                    $"sixteenth at index {i} must follow a dotted-eighth");
    }

    [Fact]
    public void DurationRates_SixteenthSprinkle_NeverOnAccentOrCadence()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,
            MinSixteenthSpacing = 1
        };

        // Eighth-pairs (None,None) interleaved with accents; the sprinkle has real
        // pairs to work on but must never put a sixteenth on (or beside) an accent.
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>();
        for (int i = 0; i < 4; i++)
        {
            b.Add(ChantNoteFlags.None);
            b.Add(ChantNoteFlags.None);
            b.Add(ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord);
        }
        var flags = b.ToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, flags.Length, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong dottedEighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE + sixteenth;
        for (int i = 0; i < flags.Length; i++)
            if ((flags[i] & ChantNoteFlags.AccentWord) != 0)
            {
                Assert.NotEqual(sixteenth, d[i]);
                Assert.NotEqual(dottedEighth, d[i]);
            }
    }

    [Fact]
    public void DurationRates_WholeAtFinal_WhenWeightFull()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightSedecuplum = 1.0,
            UsageWeightPrimum = 0.0
        };

        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(6);
        for (int i = 0; i < 5; i++) b.Add(ChantNoteFlags.StartOfNeume);
        b.Add(ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);
        var flags = b.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 6, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0, endsTheChant: true);

        Assert.Equal(ChrononTime.CHRONONS_PER_WHOLE_NOTE, d[5]);

        // D443 eighteenth amendment: the same word ending a phrase INSIDE the chant carries the
        // same final mark, but takes no whole note.
        var inner = PseudoMetricRhythmAllocator.Allocate(
            flags, 6, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0, endsTheChant: false);

        Assert.True(inner[5] < ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    }

    [Fact]
    public void DurationRates_SixteenthSprinkle_NoLeapEitherSide_NotEvenThirds()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,    // maximal sprinkle
            MinSixteenthSpacing = 2,
            UsageWeightSedecuplum = 0.0
        };

        // All-None flags → an all-eighth word: every note is an eighth-ish carve
        // candidate, so the ONLY thing that decides whether a sixteenth lands is the
        // melodic gate. The degree line is a stepwise triangle wave EXCEPT index 12,
        // a THIRD (a leap) from both neighbours. So index 11 is "step-in / third-out"
        // (the user's "terminates with a leap of a third"), index 12 leaps on both
        // sides, and index 13 is "third-in / step-out" — all three must be refused.
        int n = 24;
        int[] tri = { 0, 1, 2, 3, 2, 1 };
        var fb = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        var db = ImmutableArray.CreateBuilder<int>(n);
        for (int i = 0; i < n; i++)
        {
            fb.Add(ChantNoteFlags.None);
            db.Add(i == 12 ? 3 : tri[i % 6]); // deg[11]=1, deg[12]=3, deg[13]=1 → 3rds
        }
        var flags = fb.MoveToImmutable();
        var degrees = db.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, n, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

        // The sprinkle actually fired (the test is not vacuous).
        Assert.Contains(sixteenth, d);

        // Every placed sixteenth has NO leap (a 3rd+) on either side.
        for (int i = 0; i < d.Length; i++)
        {
            if (d[i] != sixteenth) continue;
            bool leapBefore = i > 0 && Math.Abs(degrees[i] - degrees[i - 1]) >= 2;
            bool leapAfter = i + 1 < n && Math.Abs(degrees[i + 1] - degrees[i]) >= 2;
            Assert.False(leapBefore || leapAfter,
                $"sixteenth at index {i} must not leap (a 3rd+) on either side");
        }

        // The third-flanked notes are all refused — including the step-in/third-out
        // case the user reported.
        Assert.NotEqual(sixteenth, d[11]);
        Assert.NotEqual(sixteenth, d[12]);
        Assert.NotEqual(sixteenth, d[13]);
    }

    [Fact]
    public void DurationRates_SixteenthSprinkle_NeverCarvesTheWordFinalNote()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,
            MinSixteenthSpacing = 2,
            UsageWeightSedecuplum = 0.0
        };

        // A purely stepwise line with no cadence flag on the last note: by the melodic
        // gate the final note would be a perfectly good candidate, but a word must
        // never END on a sprinkled sixteenth (a final/medial cadence is ≥ a quarter).
        int n = 14;
        int[] tri = { 0, 1, 2, 3, 2, 1 };
        var fb = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        var db = ImmutableArray.CreateBuilder<int>(n);
        for (int i = 0; i < n; i++)
        {
            fb.Add(ChantNoteFlags.None);
            db.Add(tri[i % 6]);
        }

        var d = PseudoMetricRhythmAllocator.Allocate(
            fb.MoveToImmutable(), n, TextureState.SemiOrnate, Budget,
            forceProportional: false, db.MoveToImmutable(), mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        Assert.NotEqual(ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE, d[^1]);
    }

    [Fact]
    public void DurationRates_SixteenthSprinkle_AllowedInRecitation()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,
            MinSixteenthSpacing = 2,
            UsageWeightSedecuplum = 0.0
        };

        // A recitation: every note is the SAME degree (all unisons, no steps and no
        // leaps anywhere). The corrected gate forbids only leaps-on-both-sides, so
        // repeats are admissible — sixteenths must still appear here.
        int n = 20;
        var fb = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        var db = ImmutableArray.CreateBuilder<int>(n);
        for (int i = 0; i < n; i++)
        {
            fb.Add(ChantNoteFlags.None);
            db.Add(3); // reciting tone
        }
        var flags = fb.MoveToImmutable();
        var degrees = db.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, n, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        Assert.Contains(ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE, d);
    }

    [Fact]
    public void DurationRates_SixteenthSprinkle_LeapAllowedWhenBeginningARepetition()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            UsageWeightPrimum = 1.0,
            MinSixteenthSpacing = 2,
            UsageWeightSedecuplum = 0.0
        };

        // Groups of three notes: [Q eighth] [P eighth] [P held]. The middle P is a
        // carve candidate; the leap into it (Q->P, a 5th) would normally be refused,
        // but P repeats into the held note that follows (a quarter via StartOfNeume),
        // so the sixteenth is a repercussion onset and the leap is allowed. Every
        // OTHER candidate is refused (the Q notes leap on both sides; the held notes
        // are quarters, outside the eighth-ish band), so any sixteenth that appears
        // can only be the permitted repercussion case.
        int n = 12;
        var fb = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        var db = ImmutableArray.CreateBuilder<int>(n);
        for (int g = 0; g < n / 3; g++)
        {
            fb.Add(ChantNoteFlags.None);          // Q  (eighth)
            fb.Add(ChantNoteFlags.None);          // P  (eighth, candidate)
            fb.Add(ChantNoteFlags.StartOfNeume);  // P  (held → quarter)
            db.Add(0);                            // Q
            db.Add(5);                            // P  (a 5th above Q → leap in)
            db.Add(5);                            // P  (same pitch → repetition)
        }
        var degrees = db.MoveToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            fb.MoveToImmutable(), n, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);

        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong dottedEighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE + sixteenth;

        // A repercussion sixteenth was placed despite the leap into it.
        Assert.Contains(sixteenth, d);

        // Every placed sixteenth either has no leap on either side, or begins a
        // repetition (same pitch held for a dotted-eighth or longer immediately after).
        for (int i = 0; i < d.Length; i++)
        {
            if (d[i] != sixteenth) continue;
            bool leapBefore = i > 0 && Math.Abs(degrees[i] - degrees[i - 1]) >= 2;
            bool leapAfter = i + 1 < n && Math.Abs(degrees[i + 1] - degrees[i]) >= 2;
            bool beginsRepetition = i + 1 < n
                && degrees[i + 1] == degrees[i] && d[i + 1] >= dottedEighth;
            Assert.True(beginsRepetition || !(leapBefore || leapAfter),
                $"sixteenth at index {i} must be leap-free or a repetition onset");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Strict metered realization (even-eighth body + cadence broadening)
    // ═══════════════════════════════════════════════════════════════

    private static RhythmRealizationParameters StrictMetered(int window = 3) =>
        RhythmRealizationParameters.Neutral with
        {
            PseudoMetric = true,
            EnableMeteredGradient = true,
            GradientRealization = 0.0,
            StrictCadenceApproachWindow = window,
        };

    private static int CountEqual(ulong[] values, ulong target)
    {
        int n = 0;
        foreach (var v in values)
            if (v == target) n++;
        return n;
    }

    [Fact]
    public void StrictMetered_EvenEighthBody_WithBoundedFinalBroadening()
    {
        var p = StrictMetered(window: 3);
        // 6 notes, final cadence at the end.
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord,      // 0
            ChantNoteFlags.StartOfSyllable,  // 1
            ChantNoteFlags.StartOfSyllable,  // 2
            ChantNoteFlags.StartOfSyllable,  // 3
            ChantNoteFlags.StartOfSyllable,  // 4
            ChantNoteFlags.CadenceFinal);    // 5

        var d = PseudoMetricRhythmAllocator.RealizeStrictMetered(flags, 6, p);

        ulong e = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong dq = q + e;

        // available before final = 5 - 1 - (-1) = 5; window = min(3, 5/2 = 2) = 2.
        // So indices 4,3 broaden to a quarter; 0,1,2 stay eighths; 5 = dotted quarter.
        Assert.Equal(new ulong[] { e, e, e, q, q, dq }, d);
    }

    [Fact]
    public void StrictMetered_FinalBroadensMoreThanMedial_AndNeverCrossesACadence()
    {
        var p = StrictMetered(window: 4);
        ulong e = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong dq = q + e;

        // 20 notes: a medial (internal) cadence at 9, a final cadence at 19 — both with
        // ample room so the member cap is not the limiter and the strength split shows.
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>();
        for (int i = 0; i < 20; i++) b.Add(ChantNoteFlags.StartOfSyllable);
        b[9] = ChantNoteFlags.CadenceInternal;
        b[19] = ChantNoteFlags.CadenceFinal;
        var d = PseudoMetricRhythmAllocator.RealizeStrictMetered(b.ToImmutable(), 20, p);

        Assert.Equal(q, d[9]);    // medial cadence note pinned to a quarter
        Assert.Equal(dq, d[19]);  // final cadence note pinned to a dotted quarter

        // Final approach (c=19, prev=9, available=9): window = min(4, 9/2 = 4) = 4.
        Assert.Equal(q, d[18]); Assert.Equal(q, d[17]); Assert.Equal(q, d[16]); Assert.Equal(q, d[15]);
        // Medial approach (c=9, prev=-1, available=9): desired = ceil(4/2) = 2 → window 2.
        Assert.Equal(q, d[8]); Assert.Equal(q, d[7]);
        // The medial window never crosses into the body before it, and the final window
        // never crosses the medial cadence — an even-eighth core survives in each member.
        Assert.Equal(e, d[6]);            // body before the medial approach
        Assert.Equal(e, d[10]);           // body right after the medial cadence
        Assert.Equal(e, d[14]);           // body before the final approach
        Assert.Equal(q, d[9]);            // medial cadence not overwritten by the final window
    }

    [Fact]
    public void StrictMetered_IsDeterministic_AndEveryValueIsAWholeEighth()
    {
        var p = StrictMetered(window: 3);
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>();
        for (int i = 0; i < 9; i++) b.Add(ChantNoteFlags.StartOfSyllable);
        b[4] = ChantNoteFlags.CadenceInternal;
        b[8] = ChantNoteFlags.CadenceFinal;
        var flags = b.ToImmutable();

        var d1 = PseudoMetricRhythmAllocator.RealizeStrictMetered(flags, 9, p);
        var d2 = PseudoMetricRhythmAllocator.RealizeStrictMetered(flags, 9, p);
        Assert.Equal(d1, d2); // pure function of the flag pattern — no RNG

        ulong e = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        foreach (var v in d1)
        {
            Assert.True(v >= e, "no value falls below an eighth");
            Assert.Equal(0UL, v % e); // every value is a whole multiple of an eighth
        }
    }

    [Fact]
    public void StrictMetered_EstimateMatchesAllocatedTotal()
    {
        var p = StrictMetered(window: 3);
        PseudoMetricRhythmAllocator.Parameters = p; // Allocate + Estimate read the static Parameters

        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>();
        for (int i = 0; i < 8; i++) b.Add(ChantNoteFlags.StartOfSyllable);
        b[7] = ChantNoteFlags.CadenceFinal;
        var flags = b.ToImmutable();

        var d = PseudoMetricRhythmAllocator.Allocate(
            flags, 8, TextureState.SemiOrnate, Budget,
            forceProportional: false, degrees: default, mode: 0,
            phraseStart: 0.0, phraseEnd: 1.0);
        ulong actual = 0;
        foreach (var v in d) actual += v;

        ulong est = PseudoMetricRhythmAllocator.EstimatePseudoMetricChronons(
            flags, 8, TextureState.SemiOrnate);

        Assert.Equal(actual, est); // EstimatedChronons stays in lockstep with the footprint
    }

    // ── D441: Free Metric's granularity (16, 32 or 64) ──

    private static ulong[] FreeMetricRun(int granularity, int notes = 64, double blend = 1.0)
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral with
        {
            EnableMeteredGradient = true,
            GradientRealization = 1.0,
            FreeMetricGranularity = granularity,
            ParameterizationBlend = blend,
        };
        try
        {
            return PseudoMetricRhythmAllocator.Allocate(
                NeumeRun(notes), notes, TextureState.SemiOrnate, Budget,
                forceProportional: false, degrees: default, mode: 0,
                phraseStart: 0.0, phraseEnd: 1.0);
        }
        finally { PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral; }
    }

    [Fact]
    public void Granularity64_LengthensBySixtyFourths_AndStaysOnGrid()
    {
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong s64 = ChrononTime.CHRONONS_PER_64TH_NOTE;
        bool sawSixtyFourth = false;
        for (int run = 0; run < 6 && !sawSixtyFourth; run++)
        {
            var d = FreeMetricRun(64, notes: 64 + run * 8);
            Assert.All(d, dur => Assert.True(dur >= eighth, $"a note shorter than an eighth: {dur}"));
            Assert.All(d, dur => Assert.True(dur % s64 == 0, $"{dur} is off the 1/64 grid"));
            ulong sum = 0;
            foreach (var dur in d) sum += dur;
            Assert.Equal(0UL, sum % eighth);   // each group adds exactly one eighth
            sawSixtyFourth |= d.Any(dur => dur % ChrononTime.CHRONONS_PER_32ND_NOTE != 0);
        }
        Assert.True(sawSixtyFourth, "granularity 64 should lengthen some notes by a sixty-fourth");
    }

    [Fact]
    public void Granularity16_NeverAddsThirtySecondsOrSixtyFourths()
    {
        var d = FreeMetricRun(16, notes: 80);
        ulong s16 = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        Assert.All(d, dur => Assert.True(dur % s16 == 0, $"{dur} is off the 1/16 grid"));
    }

    [Fact]
    public void Granularity32_IsTheValueBeforeTheListExisted()
    {
        Assert.Equal(32, RhythmRealizationParameters.Neutral.FreeMetricGranularity);
        var d = FreeMetricRun(32, notes: 40);
        ulong s32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
        Assert.All(d, dur => Assert.True(dur % s32 == 0, $"{dur} is off the 1/32 grid"));
    }

    [Fact]
    public void Granularity_BlendBelowOne_SnapsToItsOwnGrid()
    {
        foreach (int g in new[] { 16, 32, 64 })
        {
            ulong grain = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)g;
            var d = FreeMetricRun(g, notes: 40, blend: 0.30);
            Assert.All(d, dur => Assert.True(dur % grain == 0, $"granularity {g}: {dur} is off its grid"));
        }
    }

    [Fact]
    public void A_sixtyFourth_extension_is_written_as_a_base_note_tied_to_its_tail()
    {
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE, quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong s64 = ChrononTime.CHRONONS_PER_64TH_NOTE;
        Assert.True(Zylafaun.Services.Generators.GregorianChant.SchematicSurfaceEmitter.TrySplitExtensionValue(eighth + s64, out var b1, out var e1));
        Assert.Equal(eighth, b1); Assert.Equal(s64, e1);
        Assert.True(Zylafaun.Services.Generators.GregorianChant.SchematicSurfaceEmitter.TrySplitExtensionValue(quarter + s64, out var b2, out var e2));
        Assert.Equal(quarter, b2); Assert.Equal(s64, e2);
    }
}
