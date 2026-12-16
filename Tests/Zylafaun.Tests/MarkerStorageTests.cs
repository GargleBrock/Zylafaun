using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for context/meta marker storage (CONTEXT_META_MARKERS_DESIGN.md): markers are
    /// ChannelEvents that live inline in a voice channel's event stream but, unlike notes,
    /// are durationless (point markers open-ended; span endpoints implicit-extent) and must
    /// neither be swept by the zero-duration guard nor displace the notes they annotate.
    /// Also covers InputWorkspace.AddMarker's absolute-chronon -> measure mapping.
    /// </summary>
    public class MarkerStorageTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;   // whole
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE; // quarter

        // ─────────── ChannelBar_Voice: markers bypass the note guards ───────────

        [Fact]
        public void Voice_AddPointMarker_IsStored_NotDroppedAsZeroDuration()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // A key signature is a point marker: MetricChronons stays null. The note path's
            // zero-duration guard would silently drop it; the marker branch must store it.
            bar.AddEvent(new ZyKeySignature { StartTime = Q });

            Assert.Equal(1, bar.EventCount);
            Assert.IsType<ZyKeySignature>(bar.Events.Single());
        }

        [Fact]
        public void Voice_AddSpanEndpoint_IsStored()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // A slur endpoint is durationless too (the span's extent is implicit).
            bar.AddEvent(new ZySlur { StartTime = Q });

            Assert.Equal(1, bar.EventCount);
            Assert.IsType<ZySlur>(bar.Events.Single());
        }

        [Fact]
        public void Voice_AddMarker_DoesNotDisplaceOverlappingNote()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // A whole-note occupies the entire bar.
            bar.AddEvent(new ZyNote(startTime: 0, duration: W, pitch: 60, velocity: 80));
            Assert.Equal(1, bar.EventCount);

            // A clef marker dropped inside that note must coexist with it — NOT carve a hole
            // the way an overlapping note would (SubtractIncomingRangeFromExisting is skipped).
            bar.AddEvent(new ZyClef { StartTime = Q });

            Assert.Equal(2, bar.EventCount);
            var note = bar.Events.OfType<ZyNote>().Single();
            Assert.Equal(0UL, note.StartTime);
            Assert.Equal(W, note.MetricChronons);
        }

        // ─────────── InputWorkspace.AddMarker: chronon -> measure mapping ───────────

        [Fact]
        public void Workspace_AddMarker_MapsToMeasureAndStampsPositions()
        {
            // 4 bars of 4/4 → each bar is one whole note wide: bar 2 spans [W, 2W).
            var ws = new InputWorkspace(measureCount: 4);

            // Place a time-signature marker one quarter into bar 2, on channel 0.
            var placed = ws.AddMarker(W + Q, new ZyTimeSignature(), channel: 0);

            Assert.NotNull(placed);
            Assert.Equal(2, placed!.MeasureNumber);
            Assert.Equal(Q, placed.StartTime);            // relative to bar 2's start
            Assert.Equal(W + Q, placed.AbsoluteStartTime); // absolute position
            Assert.Equal(0, placed.Channel);

            // And it is discoverable through the workspace's event enumeration.
            Assert.Contains(ws.GetAllEvents(), e => ReferenceEquals(e, placed));
        }

        [Fact]
        public void Workspace_AddMarker_InvalidChannel_ReturnsNull()
        {
            var ws = new InputWorkspace(measureCount: 4);

            Assert.Null(ws.AddMarker(Q, new ZyClef(), channel: 99));
        }

        [Fact]
        public void Workspace_AddMarker_ChrononPastEnd_ReturnsNull()
        {
            var ws = new InputWorkspace(measureCount: 2); // total span [0, 2W)

            Assert.Null(ws.AddMarker(10 * W, new ZyClef(), channel: 0));
        }

        // ─────────── MarkerPlacement: document-agnostic over any measure list ───────────

        // Builds the same measure/channel-bar shape a Composition has (bars = ChannelBar_Voice),
        // by hand, to prove placement works over ANY document's measures — not just the workspace.
        // This is the composition-mode path (§7) that a live crosshair-click would exercise.
        private static List<Measure> BuildMeasures(int count, int channelCount)
        {
            var measures = new List<Measure>();
            for (int i = 0; i < count; i++)
            {
                var m = new Measure(i + 1, channelCount)
                {
                    StartTime = (ulong)i * W,
                    Duration = W
                };
                for (int ch = 0; ch < channelCount; ch++)
                    m.SetChannelBar(ch, new ChannelBar_Voice(ch, m.MeasureNumber));
                measures.Add(m);
            }
            return measures;
        }

        [Fact]
        public void MarkerPlacement_OverPlainMeasureList_MapsAndStores()
        {
            var measures = BuildMeasures(count: 4, channelCount: 4);

            var placed = MarkerPlacement.PlaceMarker(measures, W + Q, new ZyClef(), channel: 2);

            Assert.NotNull(placed);
            Assert.Equal(2, placed!.MeasureNumber);
            Assert.Equal(Q, placed.StartTime);            // relative to bar 2
            Assert.Equal(W + Q, placed.AbsoluteStartTime); // absolute
            Assert.Equal(2, placed.Channel);
            Assert.Contains(measures[1].GetChannelBar(2)!.Events, e => ReferenceEquals(e, placed));
        }

        [Fact]
        public void MarkerPlacement_InvalidChannelOrNoMeasure_ReturnsNull()
        {
            var measures = BuildMeasures(count: 2, channelCount: 4);

            Assert.Null(MarkerPlacement.PlaceMarker(measures, Q, new ZyClef(), channel: -1));
            Assert.Null(MarkerPlacement.PlaceMarker(measures, Q, new ZyClef(), channel: 9)); // no bar at index 9
            Assert.Null(MarkerPlacement.PlaceMarker(measures, 10 * W, new ZyClef(), channel: 0)); // past end
        }

        // ─────────── Composition.PlaceRootMarker: authored root markers, storage decision (a) ───────────

        [Fact]
        public void Composition_PlaceRootMarker_CreatesRootBarOnDemand_AndStores()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            int rootIdx = comp.GetFoundationChannel()!.ChannelIndex;
            var m2 = comp.Measures[1];

            // Deep channels are not initialized eagerly: the root's slot exists but holds no bar.
            Assert.Null(m2.GetChannelBar(rootIdx));

            ulong abs = m2.StartTime + Q;
            var placed = comp.PlaceRootMarker(abs, new ZyTimeSignature());

            Assert.NotNull(placed);
            Assert.Equal(m2.MeasureNumber, placed!.MeasureNumber);
            Assert.Equal(Q, placed.StartTime);              // placement relative to the containing cut
            Assert.Equal(abs, placed.AbsoluteStartTime);    // inferred/cached absolute position
            Assert.Equal(rootIdx, placed.Channel);

            // The bar was created on demand and holds the marker.
            var bar = m2.GetChannelBar(rootIdx);
            Assert.NotNull(bar);
            Assert.Contains(bar!.Events, e => ReferenceEquals(e, placed));
        }

        [Fact]
        public void Composition_PlaceRootMarker_SecondMarkerReusesBar()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            int rootIdx = comp.GetFoundationChannel()!.ChannelIndex;
            var m1 = comp.Measures[0];

            var first = comp.PlaceRootMarker(m1.StartTime, new ZyTimeSignature());
            var barAfterFirst = m1.GetChannelBar(rootIdx);
            var second = comp.PlaceRootMarker(m1.StartTime + Q, new ZyKeySignature());

            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Same(barAfterFirst, m1.GetChannelBar(rootIdx));
            Assert.Equal(2, barAfterFirst!.EventCount);
        }

        [Fact]
        public void Composition_PlaceRootMarker_PastEnd_ReturnsNull_NoBarCreated()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            int rootIdx = comp.GetFoundationChannel()!.ChannelIndex;
            ulong pastEnd = comp.Measures[^1].EndTime + Q;

            Assert.Null(comp.PlaceRootMarker(pastEnd, new ZyClef()));
            Assert.All(comp.Measures, m => Assert.Null(m.GetChannelBar(rootIdx)));
        }

        [Fact]
        public void Composition_PlaceRootMarker_IsDiscoverableThroughMeasureWalk()
        {
            // The flat chronological marker line is a VIEW: walking the measures in order must surface
            // root markers exactly like voice markers (this is the enumeration the MarkerLane uses).
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var placed = comp.PlaceRootMarker(comp.Measures[2].StartTime, new ZyTempoChange());

            Assert.NotNull(placed);
            var line = comp.Measures.SelectMany(m => m.GetAllEvents()).OfType<ChronLine>().ToList();
            Assert.Contains(line, m => ReferenceEquals(m, placed));
        }

        // ─────────── ChronLine / DataTags classification (role + score-visibility) ───────────

        [Fact]
        public void ChronLine_RoleTag_IsSetPerKind()
        {
            // Notation role: changes the notated/sounding reading, read in composition mode.
            Assert.Same(ReadingRole.Notation, new ZyTimeSignature().Role);
            Assert.Same(ReadingRole.Notation, new ZyKeySignature().Role);
            Assert.Same(ReadingRole.Notation, new ZyClef().Role);
            Assert.Same(ReadingRole.Notation, new ZyTuplet().Role);
            Assert.Same(ReadingRole.Notation, new ZyOttava().Role);

            // Structurally-expressive role (was "Performance").
            Assert.Same(ReadingRole.StructurallyExpressive, new ZyTempoChange().Role);
            Assert.Same(ReadingRole.StructurallyExpressive, new ZySlur().Role);
            Assert.Same(ReadingRole.StructurallyExpressive, new ZyHairpin().Role);
            Assert.Same(ReadingRole.StructurallyExpressive, new ZyPedal().Role);

            // Notation is read in composition mode; structurally-expressive is not.
            Assert.True(new ZyClef().Role!.ReadInCompositionMode);
            Assert.False(new ZyPedal().Role!.ReadInCompositionMode);
        }

        [Fact]
        public void ChronLine_ScoreVisibility_EveryEngravedKindIsBrightGreen()
        {
            // Mapping (A), engraved-symbol test: every current kind is standard notation → score-visible → bright green (D550 first amendment).
            ChronLine[] kinds =
            {
                new ZyTimeSignature(), new ZyKeySignature(), new ZyTempoChange(), new ZyClef(),
                new ZyTuplet(), new ZySlur(), new ZyHairpin(), new ZyOttava(), new ZyPedal()
            };
            foreach (var k in kinds)
            {
                Assert.NotNull(k.Visibility);
                Assert.True(k.Visibility!.IsScoreVisible);
                Assert.Equal(ScoreColor.ScoreGreen, k.Visibility.Color);
            }
        }

        [Fact]
        public void DataTags_ClassificationsAreSharedSingletons_OwnedTagsArePerInstance()
        {
            var a = new ZyClef();
            var b = new ZyClef();

            // Pure classifications are shared, stateless singletons — same instance across markers.
            Assert.Same(a.Role, b.Role);
            Assert.Same(a.Visibility, b.Visibility);

            // Typed retrieval through the general map; a wrong-type request returns null (reliable core).
            Assert.NotNull(a.Tags.Get<IReadingRole>(DataTagKeys.Role));
            Assert.Null(a.Tags.Get<IScoreVisibility>(DataTagKeys.Role));

            // An owned, per-instance tag coexists and does not leak to other instances.
            var owned = new object();
            a.Tags.Set("custom", owned);
            Assert.Same(owned, a.Tags.Get("custom"));
            Assert.False(b.Tags.Has("custom"));
        }

        [Fact]
        public void ChronLine_Defaults_AuthoredAndMeasureLevel()
        {
            var clef = new ZyClef();
            Assert.Equal(ChronOrigin.Authored, clef.Origin);
            Assert.Equal(ChronLevel.Measure, new ZyTimeSignature().Level);
        }
    }
}
