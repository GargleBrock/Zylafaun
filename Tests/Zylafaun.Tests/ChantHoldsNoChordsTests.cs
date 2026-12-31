using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Midi.Recording;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D616 (his words, 2026-12-31: "chants can't have chords. They're inherently restricted to
    /// monophony."): with a chant in the roll the keypad builds no chord, a take keeps one note of
    /// those struck together, and a copy holding a chord is not pasted. Any other melody takes
    /// chords as before.
    /// </summary>
    public class ChantHoldsNoChordsTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>Two notes, a half note each, in one bar; what makes it a chant is given by the case.</summary>
        private static MelodyAsset Melody(string kind)
        {
            bool ametric = kind == "a-metric";
            ChannelBar bar = ametric ? new ChannelBar_AMetricVoice(0, 1) : new ChannelBar_Voice(0, 1);
            bar.AddEventDirect(ametric ? new ZyAMNote(0UL, 2 * Q, 62) : new ZyNote(0UL, 2 * Q, 62, 80));
            bar.AddEventDirect(ametric
                ? new ZyAMNote(2 * Q, 2 * Q, 64) { AbsoluteStartTime = 2 * Q }
                : new ZyNote(2 * Q, 2 * Q, 64, 80) { AbsoluteStartTime = 2 * Q });
            return new MelodyAsset
            {
                Bars = ImmutableArray.Create(bar),
                BarKind = ametric ? SurfaceBarKind.Ametric : SurfaceBarKind.Metric,
                ResourceNameId = kind,
                TotalChronons = W,
                GeneratorProvenance = kind switch
                {
                    "Gregorian" => MelodyAsset.GeneratorGregorian,
                    "Byzantine" => MelodyAsset.GeneratorByzantine,
                    "row" => MelodyAsset.GeneratorTwelveToneRow,
                    _ => null,
                },
                Recipe = kind == "with its generator" ? new ChantGenerationRecipe() : null,
                ByzantineRecipe = kind == "with the Byzantine generator" ? new ByzantineChantRecipe() : null,
            };
        }

        private static PianoRollViewModel Opened(string kind)
        {
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(Melody(kind));
            Assert.True(vm.IsAssetMode);
            return vm;
        }

        [Theory]
        [InlineData("a-metric", true)]
        [InlineData("Gregorian", true)]
        [InlineData("Byzantine", true)]
        [InlineData("with its generator", true)]
        [InlineData("with the Byzantine generator", true)]
        [InlineData("melody", false)]
        [InlineData("row", false)]
        public void TheChordKeysAreGreyOnANoteOfAChant_AndLiveOnAnyOtherMelodys(string kind, bool chant) => OnSta(() =>
        {
            var vm = Opened(kind);
            Assert.Equal(chant, vm.AssetInRollIsAChant);
            vm.KeypadMode!.KeyDefinitions[KeypadKey.FuncH].Command.Execute(null);   // the Chords palette
            vm.SelectedNote = vm.AssetWorkspace!.GetAllNotes().First();
            var keys = vm.KeypadMode.KeyDefinitions;

            foreach (var key in new[] { KeypadKey.Add, KeypadKey.Subtract, KeypadKey.Multiply, KeypadKey.Divide })
                Assert.Equal(!chant, keys[key].Command.CanExecute(null));

            keys[KeypadKey.Add].Command.Execute(null);   // pressed all the same
            Assert.Equal(chant, vm.ChordUnderConstruction == null);
            if (chant) Assert.Equal(PianoRollViewModel.ChantHoldsNoChords, vm.StatusText);
        });

        /// <summary>The chant put away, the keys are what they were.</summary>
        [Fact]
        public void AMelodyOpenedAfterAChant_TakesChords() => OnSta(() =>
        {
            var vm = Opened("Gregorian");
            vm.LoadMelodyAsset(Melody("melody"));
            Assert.False(vm.AssetInRollIsAChant);
        });

        private static CapturedNoteEvent On(int pitch, double quarters) => new(true, pitch, 90, quarters * Q);
        private static CapturedNoteEvent Off(int pitch, double quarters) => new(false, pitch, 0, quarters * Q);

        [Fact]
        public void OfNotesStruckTogether_ATakeIntoAChantKeepsTheHighest_AtItsOwnLength()
        {
            var played = new[]
            {
                On(60, 0.01), On(67, 0.02), On(64, 0.03), Off(67, 0.98), Off(60, 1.97), Off(64, 1.96),
                On(65, 2.02), Off(65, 2.97),
            };
            var bar = new[] { new TakeMeasure(0, W, 4, 4) };

            var take = TakeAssembler.AssembleMonophonic(played, bar, 4.0 * Q, out int leftOut);

            Assert.Equal(new[] { (0UL, Q, 67), (2 * Q, 3 * Q, 65) }, take.Select(n => (n.Start, n.End, Assert.Single(n.Tones).Pitch)));
            Assert.Equal(2, leftOut);
            Assert.Equal(new[] { 3, 1 }, TakeAssembler.Assemble(played, bar, 4.0 * Q).Select(n => n.Tones.Count));   // elsewhere a chord, as before
        }

        [Fact]
        public void ATakeOfOneNoteAtATime_IsTheSameInAChant()
        {
            var played = new[] { On(60, 0.0), On(62, 1.0), Off(60, 1.5), Off(62, 2.0) };
            var bar = new[] { new TakeMeasure(0, W, 4, 4) };

            var take = TakeAssembler.AssembleMonophonic(played, bar, 4.0 * Q, out int leftOut);

            Assert.Equal(0, leftOut);
            Assert.Equal(TakeAssembler.Assemble(played, bar, 4.0 * Q).Select(n => (n.Start, n.End, n.Tones[0])),
                take.Select(n => (n.Start, n.End, n.Tones[0])));
        }

        /// <summary>A group copied in a composition is still there for Ctrl+V when an asset is opened in the same lanes.</summary>
        [Theory]
        [InlineData("Gregorian", true, false)]    // a chant, a chord in the copy: refused
        [InlineData("Gregorian", false, true)]    // a chant, notes alone: asked as ever
        [InlineData("melody", true, true)]        // no chant: asked as ever
        public void ACopyWithAChord_IsNotPastedIntoAChant(string kind, bool withChord, bool asks) => OnSta(() =>
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var source = c.Measures[0].GetChannelBar(1)!;
            source.AddEvent(new ZyNote(0, Q, 60, 80, 1), c);
            if (withChord)
            {
                var chord = new ZyChord { StartTime = Q, AbsoluteStartTime = Q, Channel = 1, MetricChronons = Q };
                chord.AddNote(new ZyNote(0, Q, 64, 80, 1));
                chord.AddNote(new ZyNote(0, Q, 67, 80, 1));
                source.AddEvent(chord, c);
            }
            else source.AddEvent(new ZyNote(Q, Q, 64, 80, 1) { AbsoluteStartTime = Q }, c);

            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 1 } };
            var selection = (SelectedEventSet)typeof(NoteChannelLane)
                .GetField("_selectedEvents", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(lane)!;
            foreach (var e in source.Events.Where(e => e is ZyNote or ZyChord).ToList()) selection.Add(e);
            Assert.True(lane.CopySelectionByKey());

            var vm = Opened(kind);
            string before = vm.AssetWorkspace!.ContentFingerprint();
            lane.DataContext = vm;
            Assert.True(lane.PasteCopyByKey(pointerOverLanes: false));

            Assert.Equal(asks, lane.IsAskingCopyBoxDrop);
            Assert.True(lane.HasCopyBox);   // refused or asking, the box stays
            if (!asks) Assert.Contains(PianoRollViewModel.ChantHoldsNoChords, vm.StatusText);
            Assert.Equal(before, vm.AssetWorkspace.ContentFingerprint());
        });

        private static void OnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!
                        .Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    body();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
