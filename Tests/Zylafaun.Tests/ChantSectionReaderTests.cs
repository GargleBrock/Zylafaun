using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D414 part 2a, the solo check (built 2026-10-29): a chant section is drawn as its mode
    /// letter only where it sounds alone; otherwise in the idiom of the voices sounding with
    /// it, or with its own mode's sharps and flats. The rules are the seventeenth to
    /// twenty-second amendments; the answer is one, read alike by the drawing and by
    /// performance mode (twenty-seventh).
    /// </summary>
    public class ChantSectionReaderTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static readonly ChantModeSignature DDorian = new(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic);

        // D E F G A G F D in quarters through the first two bars.
        private static readonly int[] Chant = { 62, 64, 65, 67, 69, 67, 65, 62 };

        private sealed class Piece
        {
            public Composition Comp { get; }
            public int[] Voices { get; }
            public int ChantVoice => Voices[0];
            public int Other => Voices[1];

            public Piece(int voices = 2, bool chantMarker = true)
            {
                Comp = new Composition(surfaceChannelCount: voices, initialMeasureCount: 4);
                Voices = Comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                    .OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).ToArray();
                if (chantMarker) Key(ChantVoice, 0, DDorian);
                for (int i = 0; i < Chant.Length; i++) Note(ChantVoice, (ulong)i * Q, Q, Chant[i]);
            }

            public void Note(int channel, ulong start, ulong length, int pitch)
            {
                var measure = Comp.Measures.Last(m => m.StartTime <= start);
                var bar = measure.GetChannelBar(channel) ?? measure.InitializeChannelBar(channel, Comp.GetChannelMetadata(channel)!);
                bar.AddEventDirect(new ZyNote(start - measure.StartTime, length, pitch, 80, channel, EventSourceKind.Generated));
            }

            public void Key(int channel, ulong at, IdiomSignature signature)
                => Assert.NotNull(MarkerPlacement.PlaceMarker(Comp.Measures, at, new ZyKeySignature(signature, at, channel), channel));

            // A moving line of two pitch classes, so it is neither a doubling nor a drone.
            public void Line(int channel, ulong from, ulong to)
            {
                int step = 0;
                for (ulong t = from; t < to; t += Q) Note(channel, t, Q, step++ % 2 == 0 ? 55 : 59);
            }

            public ChantSection Section(ulong at, int? channel = null)
                => new ChantSectionReader(Comp).SectionAt(channel ?? ChantVoice, at)!;
        }

        [Fact]
        public void AChantAlone_IsASolo_AndDrawnAsItsLetter()
        {
            var piece = new Piece();
            var section = piece.Section(Q);
            Assert.True(section.IsSolo);
            Assert.Equal((0UL, 4 * W), (section.Start, section.End));
            Assert.NotNull(StaffLetterMap.Resolve(piece.Comp, piece.ChantVoice, 0).ModeMark);
        }

        /// <summary>D408 seventh amendment (2026-11-22): the reader still finds the texture
        /// (for performance mode, D414 twenty-seventh amendment), but the staff is drawn with its
        /// letter whatever sounds with it; nothing draws a chant section in another idiom.</summary>
        [Fact]
        public void AChantWithTonalVoices_IsNotASolo_ButItsStaffKeepsItsLetter()
        {
            var piece = new Piece();
            var gMajor = new TonalKeySignature(new KeySignature(7, "Major"));
            piece.Key(piece.Other, 0, gMajor);
            piece.Line(piece.Other, 2 * Q, 6 * Q);

            var section = piece.Section(Q);
            Assert.False(section.IsSolo);
            Assert.Equal(gMajor, section.Adopted);
            Assert.NotNull(StaffLetterMap.Resolve(piece.Comp, piece.ChantVoice, 0).ModeMark);
        }

        [Fact]
        public void AVoiceSoundingOnlyDuringTheFirstOrLastChantNote_IsIgnored()
        {
            var piece = new Piece();
            piece.Note(piece.Other, 0, Q, 55);
            piece.Note(piece.Other, 0, Q, 59);
            piece.Note(piece.Other, 7 * Q, Q, 57);
            piece.Note(piece.Other, 7 * Q, Q, 60);
            Assert.True(piece.Section(Q).IsSolo);

            // Ringing on past the first note, it counts (two pitch classes, so not a drone).
            piece.Note(piece.Other, 0, 2 * Q, 55);
            piece.Note(piece.Other, 0, 2 * Q, 59);
            Assert.False(piece.Section(Q).IsSolo);
        }

        [Fact]
        public void AnOctaveDoublingThroughout_LeavesASolo_APartialOneDoesNot()
        {
            var whole = new Piece();
            for (int i = 0; i < Chant.Length; i++) whole.Note(whole.Other, (ulong)i * Q, Q, Chant[i] - 12);
            Assert.True(whole.Section(Q).IsSolo);

            var partial = new Piece();
            for (int i = 0; i < 4; i++) partial.Note(partial.Other, (ulong)i * Q, Q, Chant[i] - 12);
            Assert.False(partial.Section(Q).IsSolo);
        }

        [Fact]
        public void ADrone_LeavesASolo()
        {
            var piece = new Piece();
            piece.Note(piece.Other, 0, W, 50);
            piece.Note(piece.Other, W, W, 38);
            Assert.True(piece.Section(Q).IsSolo);
        }

        [Fact]
        public void AnUnpitchedVoice_NeverCounts()
        {
            var piece = new Piece();
            piece.Comp.GetChannelMetadata(piece.Other)!.ChannelKind = ChannelKind.MetricIndefPitchSurface;
            piece.Line(piece.Other, 0, 8 * Q);
            Assert.True(piece.Section(Q).IsSolo);
        }

        [Fact]
        public void ChantMarkedOrUnmarkedPartners_GiveTheModesOwnSharpsAndFlats()
        {
            var marked = new Piece();
            marked.Key(marked.Other, 0, new ChantModeSignature(4, 0, ChantMode.Dorian, ModeAmbitus.Plagal));
            marked.Line(marked.Other, Q, 7 * Q);
            AssertOwnSharpsAndFlats(marked);

            var unmarked = new Piece();
            unmarked.Line(unmarked.Other, Q, 7 * Q);
            AssertOwnSharpsAndFlats(unmarked);

            var unassigned = new Piece();
            unassigned.Key(unassigned.Other, 0, new UnassignedModeSignature(new KeySignature(11, "Locrian")));
            unassigned.Line(unassigned.Other, Q, 7 * Q);
            AssertOwnSharpsAndFlats(unassigned);

            // Aeolian and Ionian, though drawn as letters, are of no idiom a chant could adopt.
            var glarean = new Piece();
            glarean.Key(glarean.Other, 0, new GlareanModeSignature(5, 0, GlareanMode.Aeolian, ModeAmbitus.Authentic));
            glarean.Line(glarean.Other, Q, 7 * Q);
            AssertOwnSharpsAndFlats(glarean);

            static void AssertOwnSharpsAndFlats(Piece piece)
            {
                var section = piece.Section(Q);
                Assert.False(section.IsSolo);
                Assert.Null(section.Adopted);
                Assert.NotNull(StaffLetterMap.Resolve(piece.Comp, piece.ChantVoice, 0).ModeMark);
            }
        }

        [Fact]
        public void AtonalPartners_GiveTheAtonalDrawing_MixedIdiomsTheModesOwn()
        {
            var atonal = new Piece();
            atonal.Key(atonal.Other, 0, new AtonalSignature());
            atonal.Line(atonal.Other, Q, 7 * Q);
            Assert.Equal(new AtonalSignature(), atonal.Section(Q).Adopted);

            var mixed = new Piece(voices: 3);
            mixed.Key(mixed.Voices[1], 0, new AtonalSignature());
            mixed.Key(mixed.Voices[2], 0, new TonalKeySignature(new KeySignature(7, "Major")));
            mixed.Line(mixed.Voices[1], Q, 7 * Q);
            mixed.Line(mixed.Voices[2], Q, 7 * Q);
            var section = mixed.Section(Q);
            Assert.False(section.IsSolo);
            Assert.Null(section.Adopted);
        }

        [Fact]
        public void TonalPartnersInDifferentKeys_GiveTheKeySoundingLongest()
        {
            var piece = new Piece(voices: 3);
            var gMajor = new TonalKeySignature(new KeySignature(7, "Major"));
            var fMajor = new TonalKeySignature(new KeySignature(5, "Major"));
            piece.Key(piece.Voices[1], 0, gMajor);
            piece.Key(piece.Voices[2], 0, fMajor);
            piece.Line(piece.Voices[1], Q, 7 * Q);
            piece.Line(piece.Voices[2], 2 * Q, 4 * Q);
            Assert.Equal(gMajor, piece.Section(Q).Adopted);
        }

        [Fact]
        public void ASecondChantMarker_DividesTheSection()
        {
            var piece = new Piece();
            piece.Key(piece.ChantVoice, W, DDorian);
            piece.Line(piece.Other, W + Q, W + 3 * Q);

            var opening = piece.Section(Q);
            Assert.True(opening.IsSolo);
            Assert.Equal((0UL, W), (opening.Start, opening.End));
            var second = piece.Section(W + Q);
            Assert.False(second.IsSolo);
            Assert.Equal(W, second.Start);
        }

        [Fact]
        public void AMasterChannelChantMarker_IsReadForEachVoice()
        {
            var piece = new Piece(chantMarker: false);
            piece.Comp.PlaceRootMarker(0, new ZyKeySignature(DDorian));
            piece.Line(piece.Other, Q, 7 * Q);

            var reader = new ChantSectionReader(piece.Comp);
            var chant = reader.SectionAt(piece.ChantVoice, Q)!;
            var other = reader.SectionAt(piece.Other, Q)!;
            Assert.Equal((piece.ChantVoice, false), (chant.Channel, chant.IsSolo));
            Assert.Equal((piece.Other, false), (other.Channel, other.IsSolo));
            Assert.Null(chant.Adopted);   // its partner is chant-marked: the mode's own sharps and flats
        }

        [Fact]
        public void NoChantMarker_NoSection()
        {
            var piece = new Piece(chantMarker: false);
            piece.Key(piece.ChantVoice, 0, new TonalKeySignature(new KeySignature(2, "Major")));
            Assert.Null(new ChantSectionReader(piece.Comp).SectionAt(piece.ChantVoice, Q));
        }
    }
}
