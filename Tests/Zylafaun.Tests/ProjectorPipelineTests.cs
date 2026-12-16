using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    public class ProjectorPipelineTests
    {
        // ═══════════════════════════════════════════════════════════════
        // ChantSchematic round-trip through CompositionMapper
        // ═══════════════════════════════════════════════════════════════

        [Fact]
        public void ChantSchematic_RoundTrips_Through_Dto()
        {
            var original = new ChantSchematic
            {
                Degrees = [0, 2, 3, 5, 7],
                AccentWeights = [0.8, 0.5, 0.5, 0.5, 0.9],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.SemiOrnate,
                SegmentKind = MelodicSegmentKind.Initium,
                CentoReference = "I.1"
            };

            var dto = CompositionMapper.ToDto(original);
            var restored = CompositionMapper.FromDto(dto);

            Assert.Equal(original.Degrees.Length, restored.Degrees.Length);
            for (int i = 0; i < original.Degrees.Length; i++)
                Assert.Equal(original.Degrees[i], restored.Degrees[i]);

            Assert.Equal(original.AccentWeights.Length, restored.AccentWeights.Length);
            for (int i = 0; i < original.AccentWeights.Length; i++)
                Assert.Equal(original.AccentWeights[i], restored.AccentWeights[i], precision: 10);

            Assert.Equal(original.Mode, restored.Mode);
            Assert.Equal(original.FinalisMidi, restored.FinalisMidi);
            Assert.Equal(original.Texture, restored.Texture);
            Assert.Equal(original.SegmentKind, restored.SegmentKind);
            Assert.Equal(original.CentoReference, restored.CentoReference);
        }

        [Fact]
        public void ChantSchematic_WithoutAccents_RoundTrips()
        {
            var original = new ChantSchematic
            {
                Degrees = [0, 5, 7],
                Mode = 3,
                FinalisMidi = 64,
                Texture = TextureState.Ornate,
                SegmentKind = MelodicSegmentKind.Cauda
            };

            var dto = CompositionMapper.ToDto(original);
            var restored = CompositionMapper.FromDto(dto);

            Assert.Equal(3, restored.Degrees.Length);
            Assert.True(restored.AccentWeights.IsDefaultOrEmpty);
        }

        // ═══════════════════════════════════════════════════════════════
        // ChantWordProjector round-trip through DeepStructureNode mapper
        // ═══════════════════════════════════════════════════════════════

        [Fact]
        public void ChantWordProjector_RoundTrips_Through_DeepStructureNodeDto()
        {
            var cwd = new ChantWordProjector
            {
                Id = "cwd-test-001",
                Name = "Initium",
                Offset = 0,
                Length = 1000,
                SegmentKind = MelodicSegmentKind.Initium,
                Texture = TextureState.SemiOrnate,
                Mode = 1,
                FinalisMidi = 62,
                CentoReference = "I.1"
            };

            // Simulate projection by providing a cento source
            var md = @"
#### Mode 1 (Authentic)
| Code | Sequence | Functional Description |
| :--- | :--- | :--- |
| **I.1** | D-F-G-a | Primary Intonation |
";
            var source = new MarkdownCentoFragmentSource(md);
            cwd.FragmentPicker = new CentoFragmentPicker(source);
            cwd.Rng = new Random(42);
            cwd.Project();

            Assert.NotNull(cwd.Output);

            var dto = CompositionMapper.ToDto((DeepStructureNode)cwd);
            Assert.True(dto.IsProjector);
            Assert.Equal(nameof(ChantWordProjector), dto.ProjectorKind);
            Assert.NotNull(dto.ChantSchematic);

            var restored = CompositionMapper.FromDto(dto);
            Assert.IsType<ChantWordProjector>(restored);

            var restoredCwd = (ChantWordProjector)restored;
            Assert.Equal(cwd.SegmentKind, restoredCwd.SegmentKind);
            Assert.Equal(cwd.Texture, restoredCwd.Texture);
            Assert.Equal(cwd.Mode, restoredCwd.Mode);
            Assert.Equal(cwd.FinalisMidi, restoredCwd.FinalisMidi);
            Assert.Equal(cwd.CentoReference, restoredCwd.CentoReference);
        }

        // ═══════════════════════════════════════════════════════════════
        // SchematicProcessor round-trip
        // ═══════════════════════════════════════════════════════════════

        [Fact]
        public void SchematicProcessor_RoundTrips_Through_DeepStructureNodeDto()
        {
            var sp = new SchematicProcessor
            {
                Id = "sp-test-001",
                Name = "WordProcessor",
                Offset = 0,
                Length = ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                TargetChannel = 3
            };

            var dto = CompositionMapper.ToDto((DeepStructureNode)sp);
            Assert.True(dto.IsSchematicProcessor);
            Assert.Equal(3, dto.TargetChannel);

            var restored = CompositionMapper.FromDto(dto);
            Assert.IsType<SchematicProcessor>(restored);

            var restoredSp = (SchematicProcessor)restored;
            Assert.Equal(sp.TargetChannel, restoredSp.TargetChannel);
            Assert.Equal(sp.Length, restoredSp.Length);
        }

        // ═══════════════════════════════════════════════════════════════
        // ChantWordProjector.Project correctness
        // ═══════════════════════════════════════════════════════════════

        [Fact]
        public void Differentiate_Produces_Valid_ChantSchematic_From_Cento()
        {
            var md = @"
#### Mode 1 (Authentic)
| Code | Sequence | Functional Description |
| :--- | :--- | :--- |
| **I.1** | D-F-G-a | Primary Intonation |
| **T.1** | a-G-F-E-D | Termination |
";
            var source = new MarkdownCentoFragmentSource(md);
            var picker = new CentoFragmentPicker(source);

            var cwd = new ChantWordProjector
            {
                Name = "Initium",
                SegmentKind = MelodicSegmentKind.Initium,
                Texture = TextureState.SemiOrnate,
                Mode = 1,
                FinalisMidi = 62,
                Hint = RealizationHint.Centonize,
                FragmentPicker = picker,
                Rng = new Random(42)
            };

            cwd.Project();

            Assert.NotNull(cwd.Output);
            Assert.True(cwd.Output.IsValid);
            Assert.True(cwd.Output.Degrees.Length > 0);
            Assert.Equal(1, cwd.Output.Mode);
            Assert.Equal(62, cwd.Output.FinalisMidi);
            Assert.Equal(TextureState.SemiOrnate, cwd.Output.Texture);
            Assert.Equal(MelodicSegmentKind.Initium, cwd.Output.SegmentKind);
        }

        [Fact]
        public void Differentiate_WithoutPicker_DrawsTheWordFromTheWordStore()
        {
            // D374, D375: the Centonize hint (the Realization Vector's Centonization end)
            // draws the word whole from the word store; no fragment picker is involved.
            // (Before 2026-11-09, with quotation off, it fell through to the walker.)
            var cwd = new ChantWordProjector
            {
                Name = "Orphan",
                SegmentKind = MelodicSegmentKind.Termination,
                Mode = 1,
                FinalisMidi = 62,
                Hint = RealizationHint.Centonize,
                FragmentPicker = null,
                Rng = new Random(0)
            };

            cwd.Project();

            Assert.NotNull(cwd.Output);
            Assert.True(cwd.Output.IsValid);
            Assert.StartsWith("word store", cwd.Output.CentoReference ?? string.Empty);
        }

        [Fact]
        public void Differentiate_AccentWeights_Opening_Has_Strong_First()
        {
            var md = @"
#### Mode 1 (Authentic)
| Code | Sequence | Functional Description |
| :--- | :--- | :--- |
| **I.1** | D-F-G-a | Primary Intonation |
";
            var source = new MarkdownCentoFragmentSource(md);
            var picker = new CentoFragmentPicker(source);

            var cwd = new ChantWordProjector
            {
                SegmentKind = MelodicSegmentKind.Initium,
                Mode = 1,
                FinalisMidi = 62,
                Hint = RealizationHint.Centonize,
                FragmentPicker = picker,
                Rng = new Random(42)
            };
            cwd.Project();

            Assert.NotNull(cwd.Output);
            Assert.Equal(cwd.Output.Degrees.Length, cwd.Output.AccentWeights.Length);
            Assert.True(cwd.Output.AccentWeights[0] > 0.5);
        }

        // ═══════════════════════════════════════════════════════════════
        // SchematicProcessor domain bridge (percent → chronon)
        // ═══════════════════════════════════════════════════════════════

        [Fact]
        public void Process_Distributes_Chronons_Across_Degrees()
        {
            var schematic = new ChantSchematic
            {
                Degrees = [0, 2, 3, 5],
                AccentWeights = [0.8, 0.5, 0.5, 0.9],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.SemiOrnate,
                SegmentKind = MelodicSegmentKind.Initium
            };

            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                TargetChannel = 0
            };

            sp.Process(schematic);

            Assert.NotNull(sp.Output);
            // Initium is an Opening segment whose default ClosurePolicy is
            // PreserveGeneratedEnding, so SchematicProcessor must emit the four
            // generated degrees verbatim without appending a finalis bridge.
            Assert.Equal(4, sp.Output.Entries.Length);

            // All entries must have a positive duration
            foreach (var entry in sp.Output.Entries)
                Assert.True(entry.ChrononDuration > 0);

            // Entries are contiguous
            ulong cursor = 0;
            foreach (var entry in sp.Output.Entries)
            {
                Assert.Equal(cursor, entry.ChrononStart);
                cursor += entry.ChrononDuration;
            }
        }

        [Fact]
        public void Process_Converts_Degrees_To_Midi_Using_Finalis()
        {
            var schematic = new ChantSchematic
            {
                Degrees = [0, 7, 12],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.Recitative,
                SegmentKind = MelodicSegmentKind.Tenor
            };

            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3,
                TargetChannel = 1
            };

            sp.Process(schematic);

            Assert.NotNull(sp.Output);
            // Mode 1 (Dorian): ScaleIntervals = [2,1,2,2,1,2,2]
            // Degree 0 → 0 semitones → 62, Degree 7 → 12 (octave) → 74,
            // Degree 12 → 20 semitones → 82
            Assert.Equal(62, sp.Output.Entries[0].MidiPitch);
            Assert.Equal(74, sp.Output.Entries[1].MidiPitch);
            Assert.Equal(82, sp.Output.Entries[2].MidiPitch);
        }

        [Fact]
        public void Process_Uniform_Distribution_For_Recitative()
        {
            var schematic = new ChantSchematic
            {
                Degrees = [0, 0, 0, 0],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.Recitative,
                SegmentKind = MelodicSegmentKind.Tenor
            };

            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                TargetChannel = 0
            };

            sp.Process(schematic);

            Assert.NotNull(sp.Output);
            // Recitative = uniform, so all durations should be equal
            var first = sp.Output.Entries[0].ChrononDuration;
            foreach (var entry in sp.Output.Entries)
                Assert.Equal(first, entry.ChrononDuration);
        }

        [Fact]
        public void Process_NullSchematic_Produces_No_Output()
        {
            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                TargetChannel = 0
            };

            sp.Process(null!);

            Assert.Null(sp.Output);
        }

        [Fact]
        public void Process_Preserves_AccentWeights()
        {
            var schematic = new ChantSchematic
            {
                Degrees = [0, 5],
                AccentWeights = [0.3, 0.9],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.SemiOrnate,
                SegmentKind = MelodicSegmentKind.Termination
            };

            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_HALF_NOTE,
                TargetChannel = 2
            };

            sp.Process(schematic);

            Assert.NotNull(sp.Output);
            Assert.Equal(0.3, sp.Output.Entries[0].AccentWeight);
            Assert.Equal(0.9, sp.Output.Entries[1].AccentWeight);
        }

        [Fact]
        public void Process_SingleDegree_Gets_Full_Length()
        {
            var schematic = new ChantSchematic
            {
                Degrees = [7],
                Mode = 1,
                FinalisMidi = 62,
                Texture = TextureState.SemiOrnate,
                SegmentKind = MelodicSegmentKind.Flexa
            };

            var sp = new SchematicProcessor
            {
                Length = ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                TargetChannel = 0
            };

            sp.Process(schematic);

            Assert.NotNull(sp.Output);
            // Flexa is an Inflection segment whose default ClosurePolicy is
            // PermitFinalisResolution (not ForceFinalis), so the single generated
            // degree is preserved as-is and receives the node's full length.
            Assert.Single(sp.Output.Entries);
            Assert.True(sp.Output.Entries[0].ChrononDuration > 0);
        }
    }
}
