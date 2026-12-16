using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D137 — storing the annotation channel. Four things are under test: the switch that
    /// decides whether the DERIVED annotations are written (authored ones are always written and
    /// are removed only by the user); the closed registry that writes a ChronLine's DataTagSet and
    /// reads it back; the two derived marker kinds that had no saved form before D137 and so could
    /// not have been stored even with the switch on; and the ruling D139 rename's legacy alias,
    /// which keeps every file written under the old channel name "Metadata" loadable.
    /// </summary>
    public class AnnotationStorageTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <param name="storeDerivedTags">
        /// The D137 switch, passed explicitly so the test never reads the machine's own settings.
        /// </param>
        private static Composition Restore(Composition comp, bool storeDerivedTags = false) =>
            CompositionMapper.FromFileDto(
                CompositionMapper.ToFileDto(comp, globalRegistry: null, storeDerivedTags: storeDerivedTags));

        /// <summary>Places a tag on the annotation channel and returns the composition.</summary>
        private static Composition WithAnnotation(ChronLine tag, ulong at = Q)
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.EnsureAnnotationChannel();
            comp.PlaceAnnotation(at, tag);
            return comp;
        }

        // ── the switch ───────────────────────────────────────────────────────

        [Fact]
        public void SwitchOff_DerivedTagIsNotStored()
        {
            // The responsorial section declares itself Derived in its constructor.
            var comp = WithAnnotation(new ZyResponsorialSection
            {
                Group = PerformingGroup.SoloistChoir,
                SourceUnitLabel = "Verse",
                Boundary = SpanBoundary.Open
            });

            var restored = Restore(comp, storeDerivedTags: false);

            Assert.Empty(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());
        }

        [Fact]
        public void SwitchOn_DerivedTagIsStored_AndComesBackDerived()
        {
            var comp = WithAnnotation(new ZyResponsorialSection
            {
                Group = PerformingGroup.SoloistChoir,
                SourceUnitLabel = "Verse",
                Boundary = SpanBoundary.Open
            });

            var restored = Restore(comp, storeDerivedTags: true);
            var tag = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());

            // Restored AS DERIVED, not silently promoted to authored: the next projection must
            // still be free to clear and regenerate it.
            Assert.Equal(ChronOrigin.Derived, tag.Origin);
            Assert.Equal(PerformingGroup.SoloistChoir, tag.Group);
            Assert.Equal("Verse", tag.SourceUnitLabel);
            Assert.Equal(Q, tag.AbsoluteStartTime);
        }

        [Fact]
        public void SwitchOn_AuthoredTagIsStillStored_AndStaysAuthored()
        {
            var authored = new ZyResponsorialSection
            {
                Group = PerformingGroup.Choir,
                SourceUnitLabel = "Antiphon",
                Boundary = SpanBoundary.Open,
                Origin = ChronOrigin.Authored
            };

            var restored = Restore(WithAnnotation(authored), storeDerivedTags: true);
            var tag = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());

            Assert.Equal(ChronOrigin.Authored, tag.Origin);
        }

        [Fact]
        public void SwitchOff_AuthoredTagIsStoredAnyway()
        {
            // The user's rule: an authored tag is always written and is his to delete.
            var authored = new ZyResponsorialSection
            {
                Group = PerformingGroup.Choir,
                SourceUnitLabel = "Antiphon",
                Boundary = SpanBoundary.Open,
                Origin = ChronOrigin.Authored
            };

            var restored = Restore(WithAnnotation(authored), storeDerivedTags: false);

            Assert.Single(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());
        }

        // ── the two derived kinds that had no saved form before D137 ─────────

        [Fact]
        public void SwitchOn_RootLineAndTensionTag_RoundTripTheirValues()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.EnsureAnnotationChannel();
            comp.PlaceAnnotation(Q, new ZyRootLine { SyncIntervalChronons = 3840UL });
            comp.PlaceAnnotation(2 * Q, new ZyHarmonicTension { Tension = 4.25 });

            var events = Restore(comp, storeDerivedTags: true)
                .Measures.SelectMany(m => m.GetAllEvents()).ToList();

            var rootLine = Assert.Single(events.OfType<ZyRootLine>());
            Assert.Equal(3840UL, rootLine.SyncIntervalChronons);
            Assert.Equal(ChronOrigin.Derived, rootLine.Origin);

            var tension = Assert.Single(events.OfType<ZyHarmonicTension>());
            Assert.Equal(4.25, tension.Tension);
            Assert.Equal(ChronOrigin.Derived, tension.Origin);
        }

        // ── the closed tag registry ──────────────────────────────────────────

        [Fact]
        public void RegisteredTags_RoundTripAsTheVerySameInstances()
        {
            var tag = new ZyResponsorialSection { Boundary = SpanBoundary.Open };
            tag.Tags.Set(DataTagKeys.Role, ReadingRole.StructurallyExpressive);
            tag.Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
            tag.Tags.Set(DataTagKeys.OverlapPolicy, OverlapPolicy.Nestable);

            var restored = Restore(WithAnnotation(tag), storeDerivedTags: true);
            var back = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());

            // Reference equality, not merely equal values: the load-bearing tags are compared
            // by instance, so a copy would be a different tag as far as every consumer is concerned.
            Assert.Same(ReadingRole.StructurallyExpressive, back.Tags.Get(DataTagKeys.Role));
            Assert.Same(ScoreVisibility.ScoreVisible, back.Tags.Get(DataTagKeys.ScoreVisibility));
            Assert.Same(OverlapPolicy.Nestable, back.Tags.Get(DataTagKeys.OverlapPolicy));
        }

        [Fact]
        public void UnregisteredTagKey_IsRefused_AndLeavesTheRestOfTheSetAlone()
        {
            var tag = new ZyResponsorialSection { Boundary = SpanBoundary.Open };
            tag.Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            tag.Tags.Set("no-such-tag", new object());

            var restored = Restore(WithAnnotation(tag), storeDerivedTags: true);
            var back = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());

            Assert.Same(ReadingRole.Meta, back.Tags.Get(DataTagKeys.Role));
            Assert.False(back.Tags.Has("no-such-tag"));
        }

        [Fact]
        public void UnregisteredIdentifier_IsRefused_RatherThanRestoredWrong()
        {
            Assert.Null(DataTagRegistry.ValueFor(DataTagKeys.Role, "no-such-role"));
            Assert.Null(DataTagRegistry.ValueFor("no-such-tag", "meta"));
            Assert.Null(DataTagRegistry.IdFor(DataTagKeys.Role, new object()));

            // ...and the registered ones do resolve, in both directions.
            Assert.Same(ReadingRole.Meta, DataTagRegistry.ValueFor(DataTagKeys.Role, "meta"));
            Assert.Equal("meta", DataTagRegistry.IdFor(DataTagKeys.Role, ReadingRole.Meta));
        }

        [Fact]
        public void MarkerLevel_SurvivesTheRoundTrip()
        {
            // Coarse is not the ZyResponsorialSection constructor's own default, so a restored
            // Coarse proves the value came from the file rather than from the constructor.
            var tag = new ZyResponsorialSection { Boundary = SpanBoundary.Open, Level = ChronLevel.Coarse };

            var restored = Restore(WithAnnotation(tag), storeDerivedTags: true);
            var back = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());

            Assert.Equal(ChronLevel.Coarse, back.Level);
        }

        [Fact]
        public void DefaultSave_IsUnchangedByD137()
        {
            // The parameter's default must keep every existing caller writing exactly what it
            // wrote before the ruling: authored tags yes, derived tags no.
            var comp = WithAnnotation(new ZyResponsorialSection
            {
                Group = PerformingGroup.Choir,
                Boundary = SpanBoundary.Open
            });

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            Assert.Empty(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());
        }

        // ── the D139 rename's legacy alias ───────────────────────────────────

        [Fact]
        public void ChannelKindWrittenAsMetadata_StillLoadsAsTheAnnotationChannel()
        {
            // Every composition file written before ruling D139 (2026-08-11) names this channel
            // kind "Metadata". Without the alias, Enum.TryParse fails and leaves the enum's zero
            // value — DeepStructure — so the channel would come back as the wrong kind and its
            // annotations would be dropped on the way in.
            var comp = WithAnnotation(new ZyResponsorialSection
            {
                Group = PerformingGroup.Choir,
                SourceUnitLabel = "Antiphon",
                Boundary = SpanBoundary.Open,
                Origin = ChronOrigin.Authored
            });

            var file = CompositionMapper.ToFileDto(comp);

            // Rewrite the one channel back to the name the old build wrote.
            var channel = file.Composition.Channels.Single(c => c.ChannelKind == nameof(ChannelKind.Annotation));
            channel.ChannelKind = "Metadata";

            var restored = CompositionMapper.FromFileDto(file);

            var restoredChannel = restored.GetAnnotationChannel();
            Assert.NotNull(restoredChannel);
            Assert.Equal(ChannelKind.Annotation, restoredChannel!.ChannelKind);
            Assert.Single(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyResponsorialSection>());
        }

    }
}
