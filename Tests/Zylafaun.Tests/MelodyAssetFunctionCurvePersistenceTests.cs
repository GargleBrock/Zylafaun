using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Regression coverage for asset function-lane persistence: the tempo (and any
    /// other) function curve edited in the asset piano roll must survive the
    /// <see cref="MelodyAsset"/> save/load round-trip (ISS-021). Previously the
    /// curve was default-seeded on every load and never serialized.
    /// </summary>
    public class MelodyAssetFunctionCurvePersistenceTests
    {
        private static MelodyAsset MakeAssetWithTempoCurve()
        {
            var domain = new MeasureSpanEx(
                StartPositionEx.Create(1, 1, 0, 1),
                StartPositionEx.Create(5, 1, 0, 1));
            var anchors = new[]
            {
                new MeteredAnchor(StartPositionEx.Create(1, 1, 0, 1), 0.30),
                new MeteredAnchor(StartPositionEx.Create(3, 2, 1, 4), 0.85),
                new MeteredAnchor(StartPositionEx.Create(5, 1, 0, 1), 0.55),
            };
            var curve = new PiecewiseCurve(domain, anchors) { Title = "Tempo" };

            var bars = ImmutableArray.CreateBuilder<ChannelBar>();
            bars.Add(new ChannelBar_Voice(0, 1));

            return new MelodyAsset
            {
                Bars = bars.ToImmutable(),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "fn-curve-asset",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                FunctionCurves = ImmutableArray.Create(
                    new MelodyFunctionCurve(Composition.TempoCurveName, curve)),
            };
        }

        [Fact]
        public void MelodyAsset_FunctionCurve_SurvivesDtoRoundTrip()
        {
            var asset = MakeAssetWithTempoCurve();

            var dto = CompositionMapper.ToDto(asset);
            var restored = CompositionMapper.FromDto(dto);

            Assert.Single(restored.FunctionCurves);
            var fc = restored.FunctionCurves[0];
            Assert.Equal(Composition.TempoCurveName, fc.CurveName);

            var original = asset.FunctionCurves[0].Curve;
            var roundTripped = fc.Curve;

            Assert.Equal(original.Anchors.Count, roundTripped.Anchors.Count);
            for (int i = 0; i < original.Anchors.Count; i++)
            {
                var a = original.Anchors[i];
                var b = roundTripped.Anchors[i];
                Assert.Equal(a.Y, b.Y, 6);
                Assert.Equal(0, PositionComparer.Compare(a.Position, b.Position));
            }
        }

        // Legacy pre-D104 format: an asset saved with the old velocity-lane
        // snapshot must still deserialize (the load path applies it onto the
        // notes once). New saves never write this field.
        [Fact]
        public void MelodyAsset_VelocityEnvelope_SurvivesDtoRoundTrip()
        {
            var bars = ImmutableArray.CreateBuilder<ChannelBar>();
            bars.Add(new ChannelBar_Voice(0, 1));

            var snap = new VelocityEnvelopeSnapshot
            {
                DefaultVelocity = 0.5,
                Velocities =
                {
                    new VelocityEntry(0UL, 0.90),
                    new VelocityEntry(480UL, 0.20),
                },
                Aftertouch = { new AftertouchEntry(0UL, 120UL, 0.65) },
                SegmentKinds = { new SegmentKindEntry(0UL, 0, AftertouchSegmentKind.Curve) },
            };

            var asset = new MelodyAsset
            {
                Bars = bars.ToImmutable(),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "vel-asset",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                VelocityEnvelope = snap,
            };

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));

            Assert.NotNull(restored.VelocityEnvelope);
            var r = restored.VelocityEnvelope!;
            Assert.Equal(2, r.Velocities.Count);
            Assert.Equal(0.90, r.Velocities.Single(v => v.Chronon == 0UL).Velocity, 6);
            Assert.Equal(0.20, r.Velocities.Single(v => v.Chronon == 480UL).Velocity, 6);
            Assert.Single(r.Aftertouch);
            Assert.Equal(AftertouchSegmentKind.Curve, r.SegmentKinds.Single().Kind);
        }

        // D104: velocity and aftertouch are note data. A note's velocity, its
        // interpreter offset, and its aftertouch shape must survive the asset
        // DTO round-trip riding on the note itself.
        [Fact]
        public void NoteVelocityAndAftertouch_SurviveDtoRoundTrip()
        {
            var bar = new ChannelBar_Voice(0, 1);
            var note = new ZyNote
            {
                StartTime = 0,
                AbsoluteStartTime = 0,
                MetricChronons = 480,
                MidiNoteNum = 60,
                Velocity = 90,
                SemiologicalOffset = 5,
                Channel = 0
            };
            note.InsertAftertouchAnchor(120, 83);
            note.SetAftertouchSegmentKind(0, AftertouchSegmentKind.Curve);
            bar.AddEvent(note);

            var bars = ImmutableArray.CreateBuilder<ChannelBar>();
            bars.Add(bar);
            var asset = new MelodyAsset
            {
                Bars = bars.ToImmutable(),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "note-vel",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            };

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));
            var rn = restored.Bars.SelectMany(b => b.Events).OfType<ZyNote>().Single();

            Assert.Equal(90, rn.Velocity);
            Assert.Equal(5, rn.SemiologicalOffset);
            Assert.Equal(95, rn.EffectiveVelocity);
            var anchor = Assert.Single(rn.AftertouchAnchors);
            Assert.Equal(120UL, anchor.OffsetChronons);
            Assert.Equal(83, anchor.Value);
            Assert.Equal(AftertouchSegmentKind.Curve, rn.GetAftertouchSegmentKinds()[0]);
        }

        [Fact]
        public void MelodyAsset_WithoutFunctionCurves_RoundTripsToEmpty()
        {
            var bars = ImmutableArray.CreateBuilder<ChannelBar>();
            bars.Add(new ChannelBar_Voice(0, 1));
            var asset = new MelodyAsset
            {
                Bars = bars.ToImmutable(),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "no-fn-curves",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            };

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));

            Assert.True(restored.FunctionCurves.IsDefaultOrEmpty);
        }
    }
}
