using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A row marker is part of the row data (his ruling 2026-07-28, D42): the
    /// markers a tone row carries in the 12-tone Row Studio must survive the
    /// <see cref="MelodyAsset"/> save/load round trip, as ORDER POSITIONS —
    /// never converted to chronon spans, because the saved quarter notes are
    /// placeholders (D34) and a marker names a position in the row, not a
    /// moment in time.
    /// </summary>
    public class RowMarkerPersistenceTests
    {
        private static MelodyAsset MakeRowAssetWithMarkers(params RowMarker[] markers)
        {
            var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
            for (int i = 0; i < 12; i++)
            {
                bar.AddEvent(new ZyNote(
                    startTime: (ulong)i * ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                    duration: ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                    pitch: 60 + i,
                    velocity: 100,
                    channel: 0,
                    sourceKind: EventSourceKind.Generated));
            }

            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "row-with-markers",
                TotalChronons = 12 * ChrononTime.CHRONONS_PER_QUARTER_NOTE,
                TimeSignature = new TimeSignature(12, 4),
                GeneratorProvenance = MelodyAsset.GeneratorTwelveToneRow,
                RowMarkers = ImmutableArray.CreateRange(markers),
            };
        }

        [Fact]
        public void RowMarkers_SurviveDtoRoundTrip()
        {
            var asset = MakeRowAssetWithMarkers(
                new RowMarker(RowMarkerKind.Point, 0, 0, "head"),
                new RowMarker(RowMarkerKind.Span, 3, 6, "4-7: middle"),
                new RowMarker(RowMarkerKind.Span, 8, 11, "9-12:"));

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));

            Assert.Equal(3, restored.RowMarkers.Length);
            // As arrays: ImmutableArray equality compares the underlying array
            // reference, not the elements.
            Assert.Equal(asset.RowMarkers.ToArray(), restored.RowMarkers.ToArray());
        }

        [Fact]
        public void RowMarkers_SurviveJsonRoundTrip()
        {
            // The melody store writes the DTO as JSON; positions and IDs must
            // come back byte-identical through the file form as well.
            var asset = MakeRowAssetWithMarkers(
                new RowMarker(RowMarkerKind.Span, 2, 5, "3-6: answer"));

            string json = JsonSerializer.Serialize(CompositionMapper.ToDto(asset));
            var dto = JsonSerializer.Deserialize<Zylafaun.Services.Serialization.Dtos.MelodyAssetDto>(json);
            Assert.NotNull(dto);
            var restored = CompositionMapper.FromDto(dto!);

            var marker = Assert.Single(restored.RowMarkers);
            Assert.Equal(RowMarkerKind.Span, marker.Kind);
            Assert.Equal(2, marker.FirstColumn);
            Assert.Equal(5, marker.LastColumn);
            Assert.Equal("3-6: answer", marker.TextId);
        }

        [Fact]
        public void RowMarkers_AreEmptyForAssetsWithoutThem()
        {
            var asset = MakeRowAssetWithMarkers();

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));

            Assert.True(restored.RowMarkers.IsEmpty);
        }

        [Fact]
        public void RowMarkers_CorruptEntriesAreDropped()
        {
            var dto = CompositionMapper.ToDto(MakeRowAssetWithMarkers(
                new RowMarker(RowMarkerKind.Point, 4, 4, "keeper")));
            dto.RowMarkers.Add(new Zylafaun.Services.Serialization.Dtos.RowMarkerDto
            {
                Kind = "NotAKind", FirstPosition = 1, LastPosition = 2, TextId = "bad kind"
            });
            dto.RowMarkers.Add(new Zylafaun.Services.Serialization.Dtos.RowMarkerDto
            {
                Kind = "Span", FirstPosition = 7, LastPosition = 3, TextId = "backwards"
            });
            dto.RowMarkers.Add(new Zylafaun.Services.Serialization.Dtos.RowMarkerDto
            {
                Kind = "Point", FirstPosition = -1, LastPosition = -1, TextId = "negative"
            });

            var restored = CompositionMapper.FromDto(dto);

            var marker = Assert.Single(restored.RowMarkers);
            Assert.Equal("keeper", marker.TextId);
        }
    }
}
