using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D408 seventh amendment (his rule 2026-11-22): "In tonal composition, every staff may have
    /// its own key signature ... in a modal piece, all staves share the same mode." A chant
    /// mode, or any key written where the staves stand in one, goes on every pitched staff.
    /// </summary>
    public class ModalStavesTests
    {
        private static Composition ThreeVoices() => new(surfaceChannelCount: 3, initialMeasureCount: 3);

        private static IdiomSignature? SignatureOn(Composition comp, int channel, int measureIndex)
            => (comp.ChannelKeySignatureAt(channel, comp.Measures[measureIndex].StartTime)
                ?? comp.RootKeySignatureAt(comp.Measures[measureIndex].StartTime))?.Signature;

        [Fact]
        public void AChantModeWrittenOnOneStaff_GoesOnEveryStaff_ATonalKeyInATonalPieceDoesNot()
        {
            var comp = ThreeVoices();
            var staves = ModalStaves.PitchedStaves(comp);
            Assert.Equal(3, staves.Count);

            // A tonal key on one staff stays there (every staff may have its own key).
            BarSignatureEditor.Apply(comp, staves[0], 1, new BarSignatureEdit(null, true, new KeySignature(7, "Major"), null));
            Assert.IsType<TonalKeySignature>(SignatureOn(comp, staves[0], 0));
            Assert.Null(SignatureOn(comp, staves[1], 0));

            // Dorian written on the second staff at bar 2 goes on all three.
            var result = BarSignatureEditor.Apply(comp, staves[1], 2, new BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), null));
            Assert.True(result.KeyChanged);
            Assert.All(staves, ch => Assert.Equal(ChantMode.Dorian, Assert.IsType<ChantModeSignature>(SignatureOn(comp, ch, 1)).Mode));
            Assert.Contains("modal piece", result.Summary);

            // A tonal key written on one staff where the staves stand in Dorian takes them all out of it.
            BarSignatureEditor.Apply(comp, staves[2], 3, new BarSignatureEdit(null, true, new KeySignature(0, "Major"), null));
            Assert.All(staves, ch => Assert.IsType<TonalKeySignature>(SignatureOn(comp, ch, 2)));
        }

        /// <summary>D408 eighth amendment: Aeolian and Ionian, drawn as letters, are shared by
        /// every staff as the chant modes are.</summary>
        [Fact]
        public void AnIonianKeyWrittenOnOneStaff_GoesOnEveryStaff()
        {
            var comp = ThreeVoices();
            var staves = ModalStaves.PitchedStaves(comp);
            BarSignatureEditor.Apply(comp, staves[1], 2, new BarSignatureEdit(null, true, new KeySignature(0, "Ionian"), null));
            Assert.All(staves, ch => Assert.Equal(
                new GlareanModeSignature(0, 0, GlareanMode.Ionian, ModeAmbitus.Authentic), SignatureOn(comp, ch, 1)));
        }

        [Fact]
        public void TheSharedMode_IsFound_SharedAndTakenOffTogether()
        {
            var comp = ThreeVoices();
            var staves = ModalStaves.PitchedStaves(comp);
            ulong bar2 = comp.Measures[1].StartTime;
            var hypodorian = new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Plagal);

            Assert.Null(ModalStaves.ModeOfOtherStaves(comp, bar2));
            MarkerPlacement.PlaceMarker(comp.Measures, bar2, new ZyKeySignature(hypodorian, 0, staves[0]), staves[0]);
            Assert.Equal(hypodorian, ModalStaves.ModeOfOtherStaves(comp, bar2, except: staves[1]));
            Assert.Null(ModalStaves.ModeOfOtherStaves(comp, bar2, except: staves[0]));
            Assert.True(ModalStaves.KeyGoesOnEveryStaff(comp, bar2, new TonalKeySignature(new KeySignature(0, "Major")), except: staves[1]));

            // Shared: the two other staves take it, authentic or plagal alike; again, nothing.
            var undo = new System.Collections.Generic.List<System.Action>();
            Assert.Equal(2, ModalStaves.ShareAt(comp, bar2, hypodorian, except: staves[0], undo: undo));
            Assert.All(staves, ch => Assert.Equal(hypodorian, SignatureOn(comp, ch, 1)));
            Assert.Equal(0, ModalStaves.ShareAt(comp, bar2, hypodorian, except: staves[0]));

            // Undone, the two go again.
            foreach (var step in Enumerable.Reverse(undo)) step();
            Assert.Null(SignatureOn(comp, staves[1], 1));

            // Shared again, then deleted on one staff: the others go with it.
            ModalStaves.ShareAt(comp, bar2, hypodorian, except: staves[0]);
            var first = comp.ChannelKeySignatureAt(staves[0], bar2)!;
            Assert.Equal(new[] { staves[1], staves[2] },
                ModalStaves.SameChangeOnOtherStaves(comp, first).Select(k => k.Channel).ToArray());
            Assert.Equal(3, MarkerEdits.Delete(comp, comp.Measures, comp, first, null));
            Assert.Null(SignatureOn(comp, staves[2], 1));
        }
    }
}
