using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The channel resource pool and its load rules (rulings D165/D168): the pool
    /// and per-member instantiations round-trip; a file WITHOUT a pool block was
    /// written before staves became resources, and its stored surface channels —
    /// and the events they carried — fail to load, deep channels surviving.
    /// </summary>
    public class ChannelResourcePersistenceTests
    {
        [Fact]
        public void PoolAndInstantiations_RoundTrip_AndChannelsMaterialize()
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2);

            var soprano = comp.ChannelResources.Add(new ChannelResource
            {
                Name = "Soprano",
                ClefType = ClefType.TrebleG,
                MidiChannel = 3,
                MidiProgram = 7,
                DisplayColor = "#FF12AB34",
            });

            var division = new FormDivision { Label = "Exposition" };
            division.ChannelInstantiations.Add(soprano.Id);
            comp.SketchForm.Members.Add(division);

            comp.SyncSurfaceChannelsToInstantiations();
            var materialized = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
            Assert.Equal("Soprano", materialized.Name);
            Assert.Equal(soprano.Id, materialized.Parameters["ChannelResourceId"]);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var r = Assert.Single(restored.ChannelResources.Resources);
            Assert.Equal(soprano.Id, r.Id);
            Assert.Equal("Soprano", r.Name);
            Assert.Equal(ClefType.TrebleG, r.ClefType);
            Assert.Equal(3, r.MidiChannel);
            Assert.Equal("#FF12AB34", r.DisplayColor);
            Assert.True(restored.ChannelResources.NextId > soprano.Id);

            var member = Assert.IsType<FormDivision>(Assert.Single(restored.SketchForm.Members));
            Assert.Equal(soprano.Id, Assert.Single(member.ChannelInstantiations));

            // The materialized channel itself is stored and restored as a channel.
            Assert.Single(restored.ChannelMetadata.Values, c => c.IsSurface && c.Name == "Soprano");
        }

        [Fact]
        public void PreResourceFile_SurfaceChannelsAndTheirEventsFailToLoad()
        {
            // A constructor-made composition with notes stands in for an OLD file
            // once its pool block is stripped: surface channels stored, no pool.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).ToList();
            comp.GetMeasure(1)!.GetChannelBar(surface[0].ChannelIndex)!
                .AddEvent(new ZyNote(0UL, 480UL, 60, 90, surface[0].ChannelIndex, EventSourceKind.User), comp);

            int deepBefore = comp.ChannelMetadata.Values.Count(c => !c.IsSurface);

            var file = CompositionMapper.ToFileDto(comp);
            file.Composition.ChannelResources = null;   // the pre-2026-08-14 shape

            var restored = CompositionMapper.FromFileDto(file);

            Assert.DoesNotContain(restored.ChannelMetadata.Values, c => c.IsSurface);
            Assert.Equal(deepBefore, restored.ChannelMetadata.Values.Count(c => !c.IsSurface));
            Assert.Empty(restored.Measures.SelectMany(m => m.GetAllEvents()));
            Assert.False(restored.ChannelResources.Resources.Any());
        }

        [Fact]
        public void NewFile_KeepsConstructorChannelsAndNotes()
        {
            // A file that CARRIES the pool block (even empty) is a new-model file:
            // its stored surface channels restore exactly as before the ruling.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).ToList();
            comp.GetMeasure(1)!.GetChannelBar(surface[0].ChannelIndex)!
                .AddEvent(new ZyNote(0UL, 480UL, 64, 80, surface[0].ChannelIndex, EventSourceKind.User), comp);

            var file = CompositionMapper.ToFileDto(comp);
            Assert.NotNull(file.Composition.ChannelResources);   // written even when empty

            var restored = CompositionMapper.FromFileDto(file);

            Assert.Equal(2, restored.ChannelMetadata.Values.Count(c => c.IsSurface));
            // D265: the surface bars also carry the artifacts holding their unwritten
            // time, so the note is the single NOTE among them, not the single event.
            var note = Assert.Single(
                restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>());
            Assert.Equal(64, note.MidiNoteNum);
        }
    }
}
