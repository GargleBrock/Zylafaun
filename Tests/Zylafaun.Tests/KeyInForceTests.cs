using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D399 sixth amendment (2026-12-12, his "We no longer need those markers. Their functionality
    /// is better handled through the dialogs we've set up."): the keypad's whole-piece markers
    /// (Time, Key, Tmpo) are gone, and Key and Clef from a voice's marker keys in a composition.
    /// The chord readouts, which read a key only where the whole-piece Key marker stood, read the
    /// staves' own keys, where the signatures window writes them.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class KeyInForceTests
    {
        private static void SetKey(Composition comp, int channel, int measure, KeySignature key, bool allStaves)
            => Assert.True(BarSignatureEditor.Apply(comp, channel, measure,
                new BarSignatureEdit(null, true, key, null, KeyAllStaves: allStaves)).KeyChanged);

        [Fact]
        public void AKeySetInTheSignaturesWindow_IsTheKeyOfAChordOnItsStaff_AndOfTheCursorWhenAllStavesShareIt()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 4);
            var staves = ModalStaves.PitchedStaves(comp);
            ulong at = comp.Measures[2].StartTime;
            Assert.Null(KeyInForce.On(comp, staves[0], at));
            Assert.Null(KeyInForce.OfAllStaves(comp, at));
            Assert.Null(KeyInForce.OfAllStaves(null, at));

            // One staff alone: its own chords read it; notes of several staves have no one key.
            var dMajor = new KeySignature(2, "Major");
            SetKey(comp, staves[1], 1, dMajor, allStaves: false);
            Assert.Equal(dMajor, KeyInForce.On(comp, staves[1], at));
            Assert.Null(KeyInForce.On(comp, staves[0], at));
            Assert.Null(KeyInForce.OfAllStaves(comp, at));

            // Every staff: the cursor's chord reads it, from the measure it was set at.
            var eFlat = new KeySignature(2, -1, "Major");
            SetKey(comp, staves[0], 3, eFlat, allStaves: true);
            Assert.Equal(eFlat, KeyInForce.OfAllStaves(comp, at));
            Assert.Null(KeyInForce.OfAllStaves(comp, comp.Measures[1].StartTime));
        }

        [Fact]
        public void AKeyOnTheMasterChannel_OfAnOlderPiece_StillGoverns()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            var gMajor = new KeySignature(7, "Major");
            comp.PlaceRootMarker(0, new ZyKeySignature(gMajor));
            Assert.Equal(gMajor, KeyInForce.OfAllStaves(comp, 0));
            Assert.Equal(gMajor, KeyInForce.On(comp, ModalStaves.PitchedStaves(comp)[0], 0));
        }

        [Fact]
        public void TheKeypadsMarkerKeys_InAComposition_HoldNoKeyOrClefOrWholePieceMarker()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel { Composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2) };
                vm.EnterChannelMarkerMode(1);
                Assert.True(vm.IsInMarkerMode);
                string Label(KeypadKey key) => vm.KeypadMode.KeyDefinitions.TryGetValue(key, out var d)
                    ? (d.Content as System.Windows.Controls.TextBlock)?.Text ?? "" : "";
                Assert.Equal(new[] { "", "", "Tup", "Slur", "Hair", "8va", "Ped" },
                    new[] { KeypadKey.Num1, KeypadKey.Num2, KeypadKey.Num3, KeypadKey.Num4, KeypadKey.Num5, KeypadKey.Num6, KeypadKey.Num7 }
                        .Select(Label).ToArray());
                Assert.Equal("End Marking", Label(KeypadKey.Num0));

                // A chord on the staff is named in the key the signatures window wrote there.
                SetKey(vm.Composition!, 1, 1, new KeySignature(2, "Major"), allStaves: false);
                Assert.Equal(new KeySignature(2, "Major"), vm.KeyOnChannelAt(1, 0));
                Assert.Null(vm.KeyOnChannelAt(2, 0));
                vm.ExitMarkerMode();
            });
        }
    }
}
