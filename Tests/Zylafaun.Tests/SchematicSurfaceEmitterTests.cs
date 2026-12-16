using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class SchematicSurfaceEmitterTests
{
    private const ulong Budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    // ═══════════════════════════════════════════════════════════════
    // Helper: build a minimal SchematicProcessorOutput
    // ═══════════════════════════════════════════════════════════════

    private static SchematicProcessorOutput MakeOutput(
        int noteCount = 3,
        int basePitch = 60,
        ulong totalChronons = Budget,
        string? resourceNameId = "TestMelody01")
    {
        ulong perNote = totalChronons / (ulong)noteCount;
        var builder = ImmutableArray.CreateBuilder<TimedPitchEntry>(noteCount);
        ulong cursor = 0;
        for (int i = 0; i < noteCount; i++)
        {
            ulong dur = (i == noteCount - 1) ? totalChronons - cursor : perNote;
            builder.Add(new TimedPitchEntry(
                MidiPitch: basePitch + i,
                ChrononStart: cursor,
                ChrononDuration: dur,
                AccentWeight: i == 0 ? 0.8 : 0.4,
                TargetChannel: 0));
            cursor += dur;
        }

        return new SchematicProcessorOutput
        {
            Entries = builder.MoveToImmutable(),
            TotalChronons = totalChronons,
            Mode = 2, // Gregorian mode 2 (Dorian)
            FinalisMidi = 62,
            ResourceNameId = resourceNameId
        };
    }

    private static SchematicProcessorOutput MakeOutputFromDegrees(
        int[] degrees,
        int mode = 1,
        int finalisMidi = 62,
        ulong totalChronons = Budget)
    {
        ulong perNote = totalChronons / (ulong)degrees.Length;
        var contract = ModalContract.Get(mode);
        var entries = ImmutableArray.CreateBuilder<TimedPitchEntry>(degrees.Length);
        ulong cursor = 0;

        for (int i = 0; i < degrees.Length; i++)
        {
            ulong dur = (i == degrees.Length - 1) ? totalChronons - cursor : perNote;
            int midi = finalisMidi + contract.DegreeToSemitone(degrees[i]);
            entries.Add(new TimedPitchEntry(
                MidiPitch: midi,
                ChrononStart: cursor,
                ChrononDuration: dur,
                AccentWeight: 0.5,
                TargetChannel: 0));
            cursor += dur;
        }

        return new SchematicProcessorOutput
        {
            Entries = entries.MoveToImmutable(),
            TotalChronons = totalChronons,
            Mode = mode,
            FinalisMidi = finalisMidi,
            ResourceNameId = "RelativeMaximaTest"
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // Null / empty guard
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Emit_NullOutput_ReturnsNull()
    {
        var result = SchematicSurfaceEmitter.Emit(null, RhythmApproach.PseudoMetric, 0);
        Assert.Null(result);
    }

    [Fact]
    public void Emit_EmptyEntries_ReturnsNull()
    {
        var output = new SchematicProcessorOutput
        {
            Entries = ImmutableArray<TimedPitchEntry>.Empty,
            TotalChronons = Budget,
            Mode = 1, // Gregorian mode 1 (Dorian authentic); the value plays no part here
            FinalisMidi = 62
        };

        var result = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0);
        Assert.Null(result);
    }

    // ═══════════════════════════════════════════════════════════════
    // Metric emission (PseudoMetric → ZyNote in ChannelBar_Voice)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitMetric_ProducesZyNotes()
    {
        var output = MakeOutput(noteCount: 3);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0);

        Assert.NotNull(emission);
        Assert.Equal(SurfaceBarKind.Metric, emission.BarKind);
        Assert.Equal(3, emission.Events.Length);
        Assert.All(emission.Events, e => Assert.IsType<ZyNote>(e));
    }

    [Fact]
    public void EmitMetric_BarIsVoiceBar()
    {
        var output = MakeOutput();
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Single(emission.Bars);
        Assert.IsType<ChannelBar_Voice>(emission.Bars[0]);
    }

    [Fact]
    public void EmitMetric_PreservesResourceNameId()
    {
        var output = MakeOutput(resourceNameId: "Antiphon_042");
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Equal("Antiphon_042", emission.ResourceNameId);
    }

    [Fact]
    public void EmitMetric_PreservesTotalChronons()
    {
        var output = MakeOutput(totalChronons: Budget);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Equal(Budget, emission.TotalChronons);
    }

    [Fact]
    public void EmitMetric_PitchesMatchOutput()
    {
        var output = MakeOutput(noteCount: 4, basePitch: 55);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        var pitches = emission.Events.Select(e => ((ZyNote)e).MidiNoteNum).ToArray();
        Assert.Equal(new[] { 55, 56, 57, 58 }, pitches);
    }

    [Fact]
    public void EmitMetric_ChannelIndexPropagated()
    {
        var output = MakeOutput();
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 5, measureNumber: 3)!;

        Assert.Equal(5, emission.ChannelIndex);
        Assert.Equal(3, emission.Bars[0].MeasureNumber);
    }

    [Fact]
    public void EmitMetric_RhythmApproachIsPseudoMetric()
    {
        var output = MakeOutput();
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Equal(RhythmApproach.PseudoMetric, emission.RhythmApproach);
    }

    // ═══════════════════════════════════════════════════════════════
    // Solesmes emission (a-metric, ZyAMNote in ChannelBar_AMetricVoice)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitAmetric_Solesmes_ProducesZyAMNotes()
    {
        var output = MakeOutput(noteCount: 4);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.Solesmes, 1);

        Assert.NotNull(emission);
        Assert.Equal(SurfaceBarKind.Ametric, emission.BarKind);
        Assert.Equal(4, emission.Events.Length);
        Assert.All(emission.Events, e => Assert.IsType<ZyAMNote>(e));
    }

    // ═══════════════════════════════════════════════════════════════
    // A-metric emission (Semiological → ZyAMNote in ChannelBar_AMetricVoice)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitAmetric_Semiological_ProducesZyAMNotes()
    {
        var output = MakeOutput(noteCount: 2);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.Semiological, 0);

        Assert.NotNull(emission);
        Assert.Equal(SurfaceBarKind.Ametric, emission.BarKind);
        Assert.Equal(RhythmApproach.Semiological, emission.RhythmApproach);
        Assert.All(emission.Events, e => Assert.IsType<ZyAMNote>(e));
    }

    [Fact]
    public void EmitAmetric_Solesmes_BarIsAMetricBar()
    {
        var output = MakeOutput();
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.Solesmes, 0)!;

        Assert.Single(emission.Bars);
        Assert.IsType<ChannelBar_AMetricVoice>(emission.Bars[0]);
    }

    [Fact]
    public void EmitAmetric_Solesmes_PitchesMatchOutput()
    {
        var output = MakeOutput(noteCount: 3, basePitch: 67);
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.Solesmes, 0)!;

        var pitches = emission.Events.Select(e => ((ZyAMNote)e).MidiNoteNum).ToArray();
        Assert.Equal(new[] { 67, 68, 69 }, pitches);
    }

    [Fact]
    public void EmitAmetric_Solesmes_PreservesResourceNameId()
    {
        var output = MakeOutput(resourceNameId: "Hymn_007");
        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.Solesmes, 0)!;

        Assert.Equal("Hymn_007", emission.ResourceNameId);
    }

    // ═══════════════════════════════════════════════════════════════
    // AccentToVelocity mapping
    // ═══════════════════════════════════════════════════════════════

    // Dynamics are now owned by the per-composition Arsis/Thesis velocity envelope;
    // accent weight no longer drives note velocity. AccentToVelocity returns the
    // uniform DefaultEmittedVelocity regardless of input.
    [Theory]
    [InlineData(-0.3)]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public void AccentToVelocity_IsConstantDefault(double accent)
    {
        Assert.Equal(SchematicSurfaceEmitter.DefaultEmittedVelocity, SchematicSurfaceEmitter.AccentToVelocity(accent));
    }

    // ═══════════════════════════════════════════════════════════════
    // SchematicProcessor.Emit integration
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void SchematicProcessor_Emit_PseudoMetric_ProducesMetricEmission()
    {
        var schematic = new ChantSchematic
        {
            Degrees = ImmutableArray.Create(0, 2, 4, 2, 0),
            AccentWeights = ImmutableArray.Create(0.8, 0.4, 0.6, 0.4, 0.7),
            Mode = 2, // Gregorian mode 2 (Dorian)
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            EstimatedChronons = Budget
        };

        var processor = new SchematicProcessor
        {
            TargetChannel = 0,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ResourceNameId = "Introit_001"
        };
        processor.Length = Budget;
        processor.Process(schematic);
        var emission = processor.Emit();

        Assert.NotNull(emission);
        Assert.Equal(SurfaceBarKind.Metric, emission.BarKind);
        Assert.Equal(5, emission.Events.Length);
        Assert.Equal("Introit_001", emission.ResourceNameId);
        Assert.All(emission.Events, e => Assert.IsType<ZyNote>(e));
    }

    [Fact]
    public void SchematicProcessor_Emit_Solesmes_ProducesAmetricEmission()
    {
        var schematic = new ChantSchematic
        {
            Degrees = ImmutableArray.Create(0, 3, 1, 0),
            AccentWeights = ImmutableArray.Create(0.7, 0.5, 0.6, 0.7),
            Mode = 3, // Gregorian mode 3
            FinalisMidi = 64,
            Texture = TextureState.Recitative,
            EstimatedChronons = Budget
        };

        var processor = new SchematicProcessor
        {
            TargetChannel = 2,
            RhythmApproach = RhythmApproach.Solesmes,
            ResourceNameId = "Responsory_003"
        };
        processor.Length = Budget;
        processor.Process(schematic);
        var emission = processor.Emit();

        Assert.NotNull(emission);
        Assert.Equal(SurfaceBarKind.Ametric, emission.BarKind);
        Assert.Equal(4, emission.Events.Length);
        Assert.Equal("Responsory_003", emission.ResourceNameId);
        Assert.All(emission.Events, e => Assert.IsType<ZyAMNote>(e));
    }

    [Fact]
    public void SchematicProcessor_Emit_BeforeProcess_ReturnsNull()
    {
        var processor = new SchematicProcessor
        {
            TargetChannel = 0,
            RhythmApproach = RhythmApproach.PseudoMetric
        };

        Assert.Null(processor.Emit());
    }

    [Fact]
    public void Emit_TracksRelativeLocalMaxima_WhenInterveningDiatonicThirdDropExists()
    {
        // Degree sequence local maxima at +4 and +3 with an intervening 0.
        // Intervening 0 is a diatonic third below lower maximum (+3), so both maxima are accepted.
        var output = MakeOutputFromDegrees(new[] { 0, 4, 0, 3, 0 });

        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Equal(2, emission.RelativeLocalMaxima.Length);
        Assert.Equal(output.Entries[1].MidiPitch, emission.RelativeLocalMaxima[0].MidiPitch);
        Assert.Equal(output.Entries[3].MidiPitch, emission.RelativeLocalMaxima[1].MidiPitch);
    }

    [Fact]
    public void Emit_DoesNotTrackSecondRelativeMaximum_WithoutRequiredDrop()
    {
        // Degree sequence local maxima at +4 and +3, intervening +2 only.
        // +2 is not a diatonic third below the lower maximum (+3), so second maximum is rejected.
        var output = MakeOutputFromDegrees(new[] { 0, 4, 2, 3, 0 });

        var emission = SchematicSurfaceEmitter.Emit(output, RhythmApproach.PseudoMetric, 0)!;

        Assert.Single(emission.RelativeLocalMaxima);
        Assert.Equal(output.Entries[1].MidiPitch, emission.RelativeLocalMaxima[0].MidiPitch);
    }

    // ═══════════════════════════════════════════════════════════════
    // Bar-boundary splitting: notes crossing bar lines are split
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitMetricUniformBars_PseudoMetric_SplitsNoteAtBarBoundary()
    {
        // Arrange: a half note starting at beat 3 (3 quarter notes into the stream)
        // crosses the whole-note bar boundary at 4 quarters.  The emitter splits it
        // into two segments: Q in bar 0 and Q in bar 1.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0,      ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 62, ChrononStart: Q,      ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q,  ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            // This half note starts at beat 3 (3Q) and extends to 5Q, crossing bar boundary at 4Q (W).
            new TimedPitchEntry(MidiPitch: 65, ChrononStart: 3 * Q,  ChrononDuration: H, AccentWeight: 0.8, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 3 * Q + H, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0));

        ulong totalChronons = 3 * Q + H + Q; // 6 quarter-note durations = 1.5 whole notes

        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = new RhythmRealizationParameters
            {
                PseudoMetric = true
            };

            // Act
            var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
                entries, totalChronons, channelIndex: 0,
                resourceNameId: "TestSplit", mode: 1, finalisMidi: 60,
                approach: RhythmApproach.PseudoMetric);

            // Assert
            Assert.NotNull(emission);

            var notes = emission.Events.OfType<ZyNote>().ToList();

            // 5 input entries become 6 notes: the bar-crossing half note splits into 2 segments.
            Assert.Equal(6, notes.Count);

            // Two segments for pitch 65, each a quarter note.
            var splitSegments = notes.Where(n => n.MidiNoteNum == 65)
                                     .OrderBy(n => n.AbsoluteStartTime).ToList();
            Assert.Equal(2, splitSegments.Count);
            Assert.All(splitSegments, seg => Assert.Equal(Q, seg.MetricChronons));

            // Tie flags: first segment Right, last segment Left.
            Assert.Equal(TieFlags.Right, splitSegments[0].Tie);
            Assert.Equal(TieFlags.Left, splitSegments[1].Tie);

            // Non-split notes should have no tie flags.
            var nonSplit = notes.Where(n => n.MidiNoteNum != 65).ToList();
            Assert.All(nonSplit, n => Assert.True(
                n.Tie == TieFlags.None,
                $"Non-split note pitch {n.MidiNoteNum} should not have tie flags but has {n.Tie}"));
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }

    [Fact]
    public void EmitMetricUniformBars_NonPseudoMetric_SplitsNoteAtBarBoundary()
    {
        // Arrange: same entries as the pseudo-metric test but without PseudoMetric.
        // Notes crossing bar boundaries are split into segments regardless of
        // the PseudoMetric setting.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0,      ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 62, ChrononStart: Q,      ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q,  ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 65, ChrononStart: 3 * Q,  ChrononDuration: H, AccentWeight: 0.8, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 3 * Q + H, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0));

        ulong totalChronons = 3 * Q + H + Q;

        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = new RhythmRealizationParameters
            {
                PseudoMetric = false
            };

            // Act
            var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
                entries, totalChronons, channelIndex: 0,
                resourceNameId: "TestSplit", mode: 1, finalisMidi: 60,
                approach: RhythmApproach.PseudoMetric);

            // Assert
            Assert.NotNull(emission);

            var notes = emission.Events.OfType<ZyNote>().ToList();

            // 5 input entries become 6 notes: the bar-crossing half note splits into 2 segments.
            Assert.Equal(6, notes.Count);

            // Two segments for pitch 65, each a quarter note.
            var splitSegments = notes.Where(n => n.MidiNoteNum == 65)
                                     .OrderBy(n => n.AbsoluteStartTime).ToList();
            Assert.Equal(2, splitSegments.Count);
            Assert.All(splitSegments, seg => Assert.Equal(Q, seg.MetricChronons));

            // Tie flags: first segment Right, last segment Left.
            Assert.Equal(TieFlags.Right, splitSegments[0].Tie);
            Assert.Equal(TieFlags.Left, splitSegments[1].Tie);
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Trailing artifact: last bar gets an artifact if melody is shorter
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitMetricUniformBars_AppendsTrailingArtifactWhenMelodyShorterThanLastBar()
    {
        // Arrange: 6 quarter notes = 1.5 whole notes.  The last bar (bar 1)
        // has only 2 quarter notes of content, so the trailing half should
        // be a ZyArtifact.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong totalChronons = 6 * Q;

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0,     ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 62, ChrononStart: Q,     ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 65, ChrononStart: 3 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 67, ChrononStart: 4 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 69, ChrononStart: 5 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0));

        // Act
        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons, channelIndex: 0,
            resourceNameId: "TrailTest", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        // Assert: no trailing artifact because 6Q = 1.5W and totalChronons = 6Q,
        // so the last bar's capacity is exactly 2Q, fully filled.
        Assert.NotNull(emission);
        var artifacts = emission.Events.OfType<ZyArtifact>().ToList();
        Assert.Empty(artifacts);

        // Now test with totalChronons = 2 whole notes (8Q) but only 6Q of notes:
        ulong totalChronons2 = 8 * Q;
        var emission2 = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons2, channelIndex: 0,
            resourceNameId: "TrailTest2", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        Assert.NotNull(emission2);
        var artifacts2 = emission2.Events.OfType<ZyArtifact>().ToList();
        Assert.Single(artifacts2);
        Assert.Equal(2 * Q, artifacts2[0].MetricChronons); // trailing 2Q in bar 1
    }

    // ═══════════════════════════════════════════════════════════════
    // No gap-fill rests: EmitMetricUniformBars never inserts rests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitMetricUniformBars_NoRestsInserted()
    {
        // Arrange: contiguous quarter notes filling exactly 1 whole note.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong totalChronons = 4 * Q;

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0,     ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 62, ChrononStart: Q,     ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 65, ChrononStart: 3 * Q, ChrononDuration: Q, AccentWeight: 0.5, TargetChannel: 0));

        // Act
        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons, channelIndex: 0,
            resourceNameId: "NoRests", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        // Assert: no rests anywhere in the emission.
        Assert.NotNull(emission);
        var rests = emission.Events.OfType<ZyRest>().ToList();
        Assert.Empty(rests);
    }

    // ═══════════════════════════════════════════════════════════════
    // Explicit rest entries → ZyRest round-trip
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmitMetricUniformBars_RestEntry_BecomesZyRest()
    {
        // Arrange: Note – Rest – Note, contiguous within one bar.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong totalChronons = Q + Q + H; // quarter + quarter-rest + half = whole note

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: Q,
                AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: TimedPitchEntry.RestPitch, ChrononStart: Q, ChrononDuration: Q,
                AccentWeight: 0.0, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q, ChrononDuration: H,
                AccentWeight: 0.5, TargetChannel: 0));

        // Act
        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons, channelIndex: 0,
            resourceNameId: "RestRoundTrip", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        // Assert
        Assert.NotNull(emission);

        // Exactly one rest, at the expected position/duration.
        var rests = emission.Events.OfType<ZyRest>().ToList();
        Assert.Single(rests);
        Assert.Equal(Q, rests[0].AbsoluteStartTime);
        Assert.Equal(Q, rests[0].MetricChronons);

        // Two notes flanking the rest.
        var notes = emission.Events.OfType<ZyNote>().ToList();
        Assert.Equal(2, notes.Count);

        // A plain rest (not a hole) publishes no hole span.
        Assert.True(emission.HoleSpans.IsDefaultOrEmpty);
    }

    [Fact]
    public void EmitMetricUniformBars_HoleEntry_PublishesHoleSpan()
    {
        // Arrange: Note – HOLE – Note, contiguous within one bar. The hole entry is a
        // rest flagged IsHole; the emitter must publish its (emission-local) span so the
        // merge/load gap-fill can render it as a ZyArtifact rather than a ZyRest.
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong totalChronons = Q + Q + H;

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: Q,
                AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: TimedPitchEntry.RestPitch, ChrononStart: Q, ChrononDuration: Q,
                AccentWeight: 0.0, TargetChannel: 0) { IsHole = true },
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q, ChrononDuration: H,
                AccentWeight: 0.5, TargetChannel: 0));

        // Act
        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons, channelIndex: 0,
            resourceNameId: "HoleSpan", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        // Assert: exactly the hole span is published, at the hole's position/duration.
        Assert.NotNull(emission);
        var span = Assert.Single(emission!.HoleSpans);
        Assert.Equal(Q, span.Start);
        Assert.Equal(Q, span.Duration);
    }

    [Fact]
    public void EmitMetricUniformBars_SplitNoteSpanningThreeBars_TieFlagsAreRightBothLeft()
    {
        // Arrange: a note that spans 3 bars should produce segments with
        // TieFlags: Right (first), Both (middle), Left (last).
        ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        // A note starting at beat 3 of bar 0 (3Q) with duration 2W crosses
        // bars 0, 1, and 2.  Segment durations: Q (bar 0), W (bar 1), 3Q (bar 2).
        ulong noteStart = 3 * Q;
        ulong noteDuration = 2 * W;
        ulong totalChronons = noteStart + noteDuration; // 3Q + 2W = 11Q

        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: Q,
                AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 62, ChrononStart: Q, ChrononDuration: Q,
                AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 64, ChrononStart: 2 * Q, ChrononDuration: Q,
                AccentWeight: 0.5, TargetChannel: 0),
            new TimedPitchEntry(MidiPitch: 65, ChrononStart: noteStart, ChrononDuration: noteDuration,
                AccentWeight: 0.8, TargetChannel: 0));

        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = new RhythmRealizationParameters
            {
                PseudoMetric = true
            };

            // Act
            var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
                entries, totalChronons, channelIndex: 0,
                resourceNameId: "TestThreeBarTie", mode: 1, finalisMidi: 60,
                approach: RhythmApproach.PseudoMetric);

            // Assert
            Assert.NotNull(emission);

            var splitSegments = emission.Events.OfType<ZyNote>()
                .Where(n => n.MidiNoteNum == 65)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

            Assert.Equal(3, splitSegments.Count);
            Assert.Equal(TieFlags.Right, splitSegments[0].Tie);
            Assert.Equal(TieFlags.Both, splitSegments[1].Tie);
            Assert.Equal(TieFlags.Left, splitSegments[2].Tie);
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }

    [Fact]
    public void EmitMetricUniformBars_RestEntry_SplitAcrossBarBoundary()
    {
        // Arrange: A rest that straddles a bar boundary should be split,
        // just like a note would be.
        ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong totalChronons = W + H; // 1.5 bars

        var entries = ImmutableArray.Create(
            // First half-note: note in bar 1
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: H,
                AccentWeight: 0.5, TargetChannel: 0),
            // Rest spanning from mid-bar-1 across boundary into bar 2
            new TimedPitchEntry(MidiPitch: TimedPitchEntry.RestPitch, ChrononStart: H, ChrononDuration: W,
                AccentWeight: 0.0, TargetChannel: 0));

        // Act
        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons, channelIndex: 0,
            resourceNameId: "RestSplit", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        // Assert
        Assert.NotNull(emission);

        // The rest should be split into two segments (one per bar).
        var rests = emission.Events.OfType<ZyRest>().ToList();
        Assert.True(rests.Count >= 2,
            $"Expected the rest to be split across bar boundary, got {rests.Count} rest(s).");

        // First segment: from H to end of bar 1 (duration = H).
        var seg1 = rests.First(r => r.AbsoluteStartTime == H);
        Assert.Equal(H, seg1.MetricChronons);

        // Second segment: start of bar 2 (duration = H).
        var seg2 = rests.First(r => r.AbsoluteStartTime == W);
        Assert.Equal(H, seg2.MetricChronons);
    }
}
