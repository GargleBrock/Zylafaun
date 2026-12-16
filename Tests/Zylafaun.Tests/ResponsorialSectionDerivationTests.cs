using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for the responsorial-section tag derivation (ruling A22, 2026-07-19): the annotation
    /// channel, its ChannelBar_Annotation bars, and ResponsorialSectionDerivation.Regenerate — the
    /// walk over the chant-unit sheaves under RootSheaf that places one derived
    /// ZyResponsorialSection span pair per unit participating in the traditional
    /// solo-choir/regular-choir alternation.
    /// </summary>
    public class ResponsorialSectionDerivationTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        // ─────────── The traditional alternation table ───────────

        [Theory]
        [InlineData(ChantLevelKind.Antiphon, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Responsory, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Gradual, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Alleluia, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Introit, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Communion, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Offertory, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.Sequence, PerformingGroup.Choir)]
        [InlineData(ChantLevelKind.PsalmTone, PerformingGroup.SoloistChoir)]
        [InlineData(ChantLevelKind.GloriaPatri, PerformingGroup.SoloistChoir)]
        public void SideOf_ParticipatingKinds_MatchTheRuledTable(ChantLevelKind kind, PerformingGroup expected)
        {
            Assert.Equal(expected, ResponsorialSectionDerivation.SideOf(kind));
        }

        [Theory]
        [InlineData(ChantLevelKind.Tract)]
        [InlineData(ChantLevelKind.Hymn)]
        [InlineData(ChantLevelKind.BenedicamusDomino)]
        [InlineData(ChantLevelKind.UndefinedChant)]
        [InlineData(ChantLevelKind.Kyrie)]
        [InlineData(ChantLevelKind.GloriaInExcelsis)]
        [InlineData(ChantLevelKind.Credo)]
        [InlineData(ChantLevelKind.Sanctus)]
        [InlineData(ChantLevelKind.AgnusDei)]
        [InlineData(ChantLevelKind.Litany)]
        public void SideOf_NonParticipatingKinds_HaveNoSide(ChantLevelKind kind)
        {
            Assert.Null(ResponsorialSectionDerivation.SideOf(kind));
        }

        // ─────────── Annotation channel + bar type ───────────

        [Fact]
        public void Factory_MetadataKind_GetsMetadataBar()
        {
            var metadata = new ChannelMetadata(0, "Annotations", hierarchyLevel: 1)
            {
                ChannelKind = ChannelKind.Annotation
            };

            var bar = ChannelBarFactory.CreateChannelBar(metadata, measureNumber: 1);

            Assert.IsType<ChannelBar_Annotation>(bar);
        }

        [Fact]
        public void MetadataBar_AcceptsChronLine_RejectsNote()
        {
            var bar = new ChannelBar_Annotation(0, 1);

            bar.AddEvent(new ZyResponsorialSection { StartTime = 0 });
            Assert.Equal(1, bar.EventCount);

            Assert.Throws<ArgumentException>(
                () => bar.AddEvent(new ZyNote(startTime: 0, duration: W, pitch: 60, velocity: 80)));
        }

        [Fact]
        public void EnsureAnnotationChannel_IsIdempotent_AndInitializesAllBars()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);

            int first = comp.EnsureAnnotationChannel();
            int second = comp.EnsureAnnotationChannel();

            Assert.Equal(first, second);
            Assert.Equal(ChannelKind.Annotation, comp.GetAnnotationChannel()!.ChannelKind);
            Assert.False(comp.GetAnnotationChannel()!.IsSurface);
            Assert.All(comp.Measures, m => Assert.IsType<ChannelBar_Annotation>(m.GetChannelBar(first)));
        }

        // ─────────── Derivation over the projected unit sheaves ───────────

        /// <summary>
        /// Builds a composition whose RootSheaf carries one chant-unit sheaf per (kind, length)
        /// entry, tiled contiguously from chronon 0 — the shape ChantDeepStructureProjector leaves
        /// behind, with each sheaf's SourceNode set to its ChantUnitNode.
        /// </summary>
        private static Composition BuildCompositionWithUnits(params (ChantLevelKind Kind, ulong Length)[] units)
        {
            int measureCount = (int)(units.Aggregate(0UL, (sum, u) => sum + u.Length) / W);
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: Math.Max(1, measureCount));

            ulong offset = 0;
            int i = 0;
            foreach (var (kind, length) in units)
            {
                var sheaf = new Sheaf
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = $"{kind} {++i}",
                    Offset = offset,
                    Length = length,
                    Role = $"ChantSuite: {kind} {i}",
                    SourceNode = new ChantUnitNode(kind)
                };
                comp.RootSheaf.AddChild(sheaf);
                offset += length;
            }

            return comp;
        }

        [Fact]
        public void Regenerate_RespondVerseRespond_TagsAllThreeSections()
        {
            // Respond [0,W) · psalm verse [W,2W) · respond reprise [2W,4W) — 4 bars of 4/4.
            var comp = BuildCompositionWithUnits(
                (ChantLevelKind.Responsory, W),
                (ChantLevelKind.PsalmTone, W),
                (ChantLevelKind.Responsory, 2 * W));

            int sections = ResponsorialSectionDerivation.Regenerate(comp);

            Assert.Equal(3, sections);

            var channel = comp.GetAnnotationChannel();
            Assert.NotNull(channel);

            var tags = comp.Measures
                .Select(m => m.GetChannelBar(channel!.ChannelIndex))
                .Where(b => b != null)
                .SelectMany(b => b!.Events)
                .OfType<ZyResponsorialSection>()
                .OrderBy(t => t.AbsoluteStartTime)
                .ThenBy(t => t.Boundary)
                .ToList();

            Assert.Equal(6, tags.Count);
            Assert.All(tags, t => Assert.Equal(ChronOrigin.Derived, t.Origin));

            // Three spans, each a linked Open/Close pair.
            var spans = tags.GroupBy(t => t.SpanId).ToList();
            Assert.Equal(3, spans.Count);
            Assert.All(spans, s =>
            {
                Assert.Single(s, t => t.Boundary == SpanBoundary.Open);
                Assert.Single(s, t => t.Boundary == SpanBoundary.Close);
            });

            // Positions and groups follow the unit tiling; the final Close sits at the
            // composition's exclusive end (4W), the one spot plain placement cannot reach.
            var opens = tags.Where(t => t.Boundary == SpanBoundary.Open).OrderBy(t => t.AbsoluteStartTime).ToList();
            var closes = tags.Where(t => t.Boundary == SpanBoundary.Close).OrderBy(t => t.AbsoluteStartTime).ToList();
            Assert.Equal(new ulong[] { 0, W, 2 * W }, opens.Select(t => t.AbsoluteStartTime));
            Assert.Equal(new ulong[] { W, 2 * W, 4 * W }, closes.Select(t => t.AbsoluteStartTime));
            Assert.Equal(
                new[] { PerformingGroup.Choir, PerformingGroup.SoloistChoir, PerformingGroup.Choir },
                opens.Select(t => t.Group));
        }

        [Theory]
        [InlineData(AssemblageKind.ResponsorialProlix)]
        [InlineData(AssemblageKind.ResponsorialShort)]
        public void ResponsorialTemplates_VerseSlot_IsSoloChoir(AssemblageKind kind)
        {
            // The responsory's verse is Responsory-kind (the kind table cannot see the hand-off),
            // so the template must mark it solo choir explicitly.
            var slots = AssemblageTemplate.GetSlots(kind);

            Assert.Equal(3, slots.Length);
            Assert.Null(slots[0].Group);
            Assert.Equal(PerformingGroup.SoloistChoir, slots[1].Group);
            Assert.Null(slots[2].Group);
        }

        [Fact]
        public void Regenerate_ResponsorialTemplateShape_OverrideMakesTheVerseSolo()
        {
            // Respond–Verse–Repetenda, ALL of kind Responsory (the real template shape):
            // without the per-unit override every unit would sit on the regular-choir side
            // and nothing would be emitted. The override on the verse restores the hand-off.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);

            var kinds = new[] { ChantLevelKind.Responsory, ChantLevelKind.Responsory, ChantLevelKind.Responsory };
            var lengths = new ulong[] { W, W, 2 * W };
            ulong offset = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                var unit = new ChantUnitNode(kinds[i]);
                if (i == 1) unit.PerformingGroupOverride = PerformingGroup.SoloistChoir;
                comp.RootSheaf.AddChild(new Sheaf
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = i == 1 ? "Verse" : "Respond",
                    Offset = offset,
                    Length = lengths[i],
                    Role = "ChantSuite: Responsory",
                    SourceNode = unit
                });
                offset += lengths[i];
            }

            int sections = ResponsorialSectionDerivation.Regenerate(comp);

            Assert.Equal(3, sections);
            int channelIndex = comp.GetAnnotationChannel()!.ChannelIndex;
            var opens = comp.Measures
                .Select(m => m.GetChannelBar(channelIndex))
                .Where(b => b != null)
                .SelectMany(b => b!.Events)
                .OfType<ZyResponsorialSection>()
                .Where(t => t.Boundary == SpanBoundary.Open)
                .OrderBy(t => t.AbsoluteStartTime)
                .ToList();
            Assert.Equal(
                new[] { PerformingGroup.Choir, PerformingGroup.SoloistChoir, PerformingGroup.Choir },
                opens.Select(t => t.Group));
        }

        // ─────────── Asset-timeline sections (the Save Asset path) ───────────

        [Fact]
        public void ComputeAssetSections_ResponsorialShape_UsesOverride_AndRealizedSpans()
        {
            var units = new[]
            {
                new ChantUnitNode(ChantLevelKind.Responsory),
                new ChantUnitNode(ChantLevelKind.Responsory) { PerformingGroupOverride = PerformingGroup.SoloistChoir },
                new ChantUnitNode(ChantLevelKind.Responsory)
            };
            var spans = new (ulong Start, ulong End)[] { (0, W), (W + 100, 2 * W), (2 * W + 100, 4 * W) };

            var sections = ResponsorialSectionDerivation.ComputeAssetSections(units, spans);

            Assert.Equal(3, sections.Length);
            Assert.Equal(
                new[] { PerformingGroup.Choir, PerformingGroup.SoloistChoir, PerformingGroup.Choir },
                sections.Select(s => s.Group));
            Assert.Equal(0UL, sections[0].StartChronon);
            Assert.Equal(W, sections[0].DurationChronons);
            Assert.Equal(W + 100, sections[1].StartChronon);
            Assert.Equal(W - 100, sections[1].DurationChronons);
        }

        [Fact]
        public void ComputeAssetSections_OneGroupOnly_ReturnsEmpty()
        {
            var units = new[]
            {
                new ChantUnitNode(ChantLevelKind.Antiphon),
                new ChantUnitNode(ChantLevelKind.Antiphon)
            };
            var spans = new (ulong Start, ulong End)[] { (0, W), (W, 2 * W) };

            Assert.Empty(ResponsorialSectionDerivation.ComputeAssetSections(units, spans));
        }

        [Fact]
        public void ComputeAssetSections_CountMismatch_ReturnsEmpty_NotAGuess()
        {
            var units = new[]
            {
                new ChantUnitNode(ChantLevelKind.Responsory),
                new ChantUnitNode(ChantLevelKind.PsalmTone)
            };
            var spans = new (ulong Start, ulong End)[] { (0, W) };

            Assert.Empty(ResponsorialSectionDerivation.ComputeAssetSections(units, spans));
        }

        [Fact]
        public void Regenerate_RunTwice_DoesNotDuplicate()
        {
            var comp = BuildCompositionWithUnits(
                (ChantLevelKind.Antiphon, W),
                (ChantLevelKind.PsalmTone, W),
                (ChantLevelKind.Antiphon, 2 * W));

            ResponsorialSectionDerivation.Regenerate(comp);
            ResponsorialSectionDerivation.Regenerate(comp);

            int channelIndex = comp.GetAnnotationChannel()!.ChannelIndex;
            int endpointCount = comp.Measures
                .Select(m => m.GetChannelBar(channelIndex))
                .Where(b => b != null)
                .SelectMany(b => b!.Events)
                .OfType<ZyResponsorialSection>()
                .Count();

            Assert.Equal(6, endpointCount);
        }

        [Fact]
        public void Regenerate_OneGroupOnly_EmitsNothing_AndCreatesNoChannel()
        {
            // Two antiphons, no verse units: no back-and-forth exists, so nothing is marked.
            var comp = BuildCompositionWithUnits(
                (ChantLevelKind.Antiphon, 2 * W),
                (ChantLevelKind.Antiphon, 2 * W));

            int sections = ResponsorialSectionDerivation.Regenerate(comp);

            Assert.Equal(0, sections);
            Assert.Null(comp.GetAnnotationChannel());
        }

        [Fact]
        public void Regenerate_AuthoredTag_Survives()
        {
            var comp = BuildCompositionWithUnits(
                (ChantLevelKind.Responsory, 2 * W),
                (ChantLevelKind.PsalmTone, 2 * W));

            ResponsorialSectionDerivation.Regenerate(comp);

            // The user hand-places a tag; a later regeneration must leave it alone.
            var authored = new ZyResponsorialSection
            {
                Group = PerformingGroup.SoloistChoir,
                Origin = ChronOrigin.Authored
            };
            Assert.NotNull(comp.PlaceAnnotation(W, authored));

            ResponsorialSectionDerivation.Regenerate(comp);

            int channelIndex = comp.GetAnnotationChannel()!.ChannelIndex;
            var all = comp.Measures
                .Select(m => m.GetChannelBar(channelIndex))
                .Where(b => b != null)
                .SelectMany(b => b!.Events)
                .OfType<ZyResponsorialSection>()
                .ToList();

            Assert.Contains(all, t => ReferenceEquals(t, authored));
            Assert.Equal(4, all.Count(t => t.Origin == ChronOrigin.Derived)); // 2 sections × 2 endpoints
        }
    }
}
