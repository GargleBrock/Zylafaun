using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D399 fourth amendment (2026-12-12, his "For now, yes"): the Key's third list in the
    /// measure numbers' signatures window offers the six modes drawn as letters, each authentic
    /// and plagal, beside Major and Minor, and the mode is written with the form picked.
    /// </summary>
    public class BarSignatureModeListTests
    {
        private static IdiomSignature? SignatureOn(Composition comp, int channel, int measureIndex)
            => (comp.ChannelKeySignatureAt(channel, comp.Measures[measureIndex].StartTime)
                ?? comp.RootKeySignatureAt(comp.Measures[measureIndex].StartTime))?.Signature;

        [Fact]
        public void TheList_OpensOnTheKeyInForce_AModeByItsNameAndForm()
        {
            var modes = BarSignatureEditDialog.Modes;
            Assert.Equal(14, modes.Count);
            Assert.DoesNotContain(modes, m => m.Mode == "Locrian"); // no letter

            // No key on the staff: Major. A tonal key: Major or Minor.
            Assert.Equal("Major", modes[BarSignatureEditDialog.ModeIndexOf(null, null)].Display);
            Assert.Equal("Major", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(7, "Major"), null)].Display);
            Assert.Equal("Minor", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(9, "HarmonicMinor"), null)].Display);

            // A mode by its form; one saved with neither opens as authentic.
            Assert.Equal("Dorian", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(2, "Dorian"), ModeAmbitus.Authentic)].Display);
            Assert.Equal("Hypodorian", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(2, "Dorian"), ModeAmbitus.Plagal)].Display);
            Assert.Equal("Hypoaeolian", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(9, "Aeolian"), ModeAmbitus.Plagal)].Display);
            Assert.Equal("Ionian", modes[BarSignatureEditDialog.ModeIndexOf(new KeySignature(0, "Ionian"), null)].Display);

            // A mode the list does not hold leaves it blank.
            Assert.Equal(-1, BarSignatureEditDialog.ModeIndexOf(new KeySignature(11, "Locrian"), null));
        }

        [Fact]
        public void AModeIsWrittenWithTheFormPicked_OnEveryStaff_AndTheLaneReadsItBack()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 3);
            var staves = ModalStaves.PitchedStaves(comp);

            // Hypomixolydian on G written on the second staff at measure 2 goes on all three.
            var result = BarSignatureEditor.Apply(comp, staves[1], 2,
                new BarSignatureEdit(null, true, new KeySignature(7, "Mixolydian"), null, KeyAmbitus: ModeAmbitus.Plagal));
            Assert.True(result.KeyChanged);
            Assert.Contains("G Hypomixolydian (plagal)", result.Summary);
            var hypomixolydian = new ChantModeSignature(4, 0, ChantMode.Mixolydian, ModeAmbitus.Plagal);
            Assert.All(staves, ch => Assert.Equal(hypomixolydian, SignatureOn(comp, ch, 1)));

            // The window's row for a staff carries the form, so the list opens on Hypomixolydian.
            var lane = BarSignatures.Build(comp, comp.Measures[1]).First(l => l.ChannelIndex == staves[0]);
            Assert.Equal(ModeAmbitus.Plagal, lane.KeyAmbitus);
            Assert.Equal("Hypomixolydian",
                BarSignatureEditDialog.Modes[BarSignatureEditDialog.ModeIndexOf(lane.Key, lane.KeyAmbitus)].Display);

            // The same mode asked for as authentic is a change, and changes every staff.
            var again = BarSignatureEditor.Apply(comp, staves[0], 2,
                new BarSignatureEdit(null, true, new KeySignature(7, "Mixolydian"), null));
            Assert.True(again.KeyChanged);
            Assert.All(staves, ch => Assert.Equal(
                new ChantModeSignature(4, 0, ChantMode.Mixolydian, ModeAmbitus.Authentic), SignatureOn(comp, ch, 1)));

            // Asked for once more as it stands: nothing is written.
            Assert.False(BarSignatureEditor.Apply(comp, staves[2], 2,
                new BarSignatureEdit(null, true, new KeySignature(7, "Mixolydian"), null)).KeyChanged);

            // A tonal key's row has no form.
            var tonal = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int only = ModalStaves.PitchedStaves(tonal)[0];
            BarSignatureEditor.Apply(tonal, only, 1, new BarSignatureEdit(null, true, new KeySignature(7, "Major"), null));
            Assert.Null(BarSignatures.Build(tonal, tonal.Measures[0]).First().KeyAmbitus);
        }
    }
}
