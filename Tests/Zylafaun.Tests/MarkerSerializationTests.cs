using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Round-trip coverage for ChronLine marker serialization: authored markers — the nine
    /// keypad kinds plus the hand-placed responsorial section — survive a save/load with
    /// their values and positions; derived markers (tension tags, derived responsorial
    /// spans) are regenerated from their sources and must NOT be written — and, in
    /// particular, must not leak out under the DTO's default "ZyNote" discriminator and
    /// return as phantom notes. Also covers Composition.RootKeySignatureAt, the reading
    /// counterpart of PlaceRootMarker.
    /// </summary>
    public class MarkerSerializationTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;   // whole
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE; // quarter

        private static Composition Restore(Composition comp) =>
            CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

        [Fact]
        public void FileRoundTrip_AuthoredRootMarkers_SurviveWithValues()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);

            comp.PlaceRootMarker(0, new ZyTimeSignature(new TimeSignature(3, 4)));
            comp.PlaceRootMarker(Q, new ZyKeySignature(new KeySignature(3, "Dorian")));
            comp.PlaceRootMarker(W, new ZyTempoChange(96.5));
            comp.PlaceRootMarker(W + Q, new ZyClef(Models.Theory.ClefType.BassF));

            var restored = Restore(comp);
            var markers = restored.Measures.SelectMany(m => m.GetAllEvents())
                .OfType<ChronLine>().OrderBy(m => m.AbsoluteStartTime).ToList();

            Assert.Equal(4, markers.Count);
            Assert.All(markers, m => Assert.Equal(ChronOrigin.Authored, m.Origin));

            var timeSig = Assert.IsType<ZyTimeSignature>(markers[0]);
            Assert.Equal(3, timeSig.Signature.BeatsPerMeasure);
            Assert.Equal(4, timeSig.Signature.BeatUnit);

            var keySig = Assert.IsType<ZyKeySignature>(markers[1]);
            Assert.Equal(3, keySig.Key!.Value.TonicPitchClass);
            Assert.Equal("Dorian", keySig.Key!.Value.Mode);
            Assert.Equal(Q, keySig.AbsoluteStartTime);

            var tempo = Assert.IsType<ZyTempoChange>(markers[2]);
            Assert.Equal(96.5, tempo.Bpm);

            var clef = Assert.IsType<ZyClef>(markers[3]);
            Assert.Equal(Models.Theory.ClefType.BassF, clef.Clef);
        }

        [Fact]
        public void FileRoundTrip_SpanMarkers_KeepPairIdentityAndValues()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            int voice = comp.ChannelMetadata.Values.First(c => c.IsSurface).ChannelIndex;

            var open = new ZyTuplet { ActualCount = 5, NormalCount = 4, Boundary = SpanBoundary.Open };
            var close = new ZyTuplet { ActualCount = 5, NormalCount = 4, Boundary = SpanBoundary.Close, SpanId = open.SpanId };
            MarkerPlacement.PlaceMarker(comp.Measures, Q, open, voice);
            MarkerPlacement.PlaceMarker(comp.Measures, W, close, voice);

            var hairpin = new ZyHairpin { Direction = HairpinDirection.Diminuendo };
            MarkerPlacement.PlaceMarker(comp.Measures, 2 * W, hairpin, voice);

            var restored = Restore(comp);
            var tuplets = restored.Measures.SelectMany(m => m.GetAllEvents())
                .OfType<ZyTuplet>().OrderBy(t => t.AbsoluteStartTime).ToList();

            Assert.Equal(2, tuplets.Count);
            Assert.Equal(SpanBoundary.Open, tuplets[0].Boundary);
            Assert.Equal(SpanBoundary.Close, tuplets[1].Boundary);
            Assert.Equal(tuplets[0].SpanId, tuplets[1].SpanId);   // the pair stays linked
            Assert.All(tuplets, t => { Assert.Equal(5, t.ActualCount); Assert.Equal(4, t.NormalCount); });

            var restoredHairpin = restored.Measures.SelectMany(m => m.GetAllEvents())
                .OfType<ZyHairpin>().Single();
            Assert.Equal(HairpinDirection.Diminuendo, restoredHairpin.Direction);
        }

        [Fact]
        public void FileRoundTrip_DerivedMarkers_AreNotWritten_AndNeverBecomePhantomNotes()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            int voice = comp.ChannelMetadata.Values.First(c => c.IsSurface).ChannelIndex;

            // A derived marker (the tension tag declares itself Derived in its constructor).
            var tension = new ZyHarmonicTension { Tension = 4.2, StartTime = Q, Channel = voice };
            comp.Measures[0].GetChannelBar(voice)!.AddEvent(tension, comp);

            int noteCountBefore = comp.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().Count();

            var restored = Restore(comp);
            var restoredEvents = restored.Measures.SelectMany(m => m.GetAllEvents()).ToList();

            Assert.Empty(restoredEvents.OfType<ZyHarmonicTension>());
            // The old defect: an unhandled ChronLine serialized under the DTO's default
            // "ZyNote" type and came back as a spurious middle-C note.
            Assert.Equal(noteCountBefore, restoredEvents.OfType<ZyNote>().Count());
        }

        [Fact]
        public void RootKeySignatureAt_ReturnsTheLatestAuthoredMarkerAtOrBefore()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(0, "Major")));
            comp.PlaceRootMarker(2 * W, new ZyKeySignature(new KeySignature(3, "Dorian")));

            Assert.Equal(0, comp.RootKeySignatureAt(Q)!.Key!.Value.TonicPitchClass);
            Assert.Equal(0, comp.RootKeySignatureAt(2 * W - 1)!.Key!.Value.TonicPitchClass);
            Assert.Equal(3, comp.RootKeySignatureAt(2 * W)!.Key!.Value.TonicPitchClass);
            Assert.Equal(3, comp.RootKeySignatureAt(3 * W)!.Key!.Value.TonicPitchClass);
        }

        [Fact]
        public void RootKeySignatureAt_SurvivesRoundTrip()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.PlaceRootMarker(W, new ZyKeySignature(new KeySignature(10, "Mixolydian")));

            var restored = Restore(comp);

            Assert.Null(restored.RootKeySignatureAt(0));
            var inForce = restored.RootKeySignatureAt(3 * W);
            Assert.NotNull(inForce);
            Assert.Equal(10, inForce!.Key!.Value.TonicPitchClass);
            Assert.Equal("Mixolydian", inForce.Key!.Value.Mode);
        }
    }
}
