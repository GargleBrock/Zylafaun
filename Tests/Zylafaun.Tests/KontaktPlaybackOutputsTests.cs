using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D281 eleventh amendment: while Kontakt is open and listening to a MIDI
    /// out port, a composition plays through MIDI Out and not through the soundfont
    /// engine, and nothing of that is written into the composition.
    /// </summary>
    public sealed class KontaktPlaybackOutputsTests : IDisposable
    {
        private const string Cable = @"\\?\swd#midisrv#midiu_bloop_mycable#{e7cce071-3c03-423f-88d3-f1045d02552b}";

        // The layout midi.exe prints (enumerate active-sessions --verbose), shortened.
        private const string Report =
            "Windows MIDI Services Console\r\n\r\nActive Windows MIDI Services Sessions\r\n\r\n" +
            "Kontakt 8.exe [12860]\r\n  > Name                                 WinMM client\r\n" +
            "  Connected to 1 endpoints:\r\n" +
            "    \\\\?\\swd#mmdevapi#midiu_bloop_mycable_0_0#{504be32c-ccf6-4d2c-b73f-6f8b3747e22b} x1\r\n" +
            "      \\\\?\\swd#mmdevapi#midiu_bloop_mycable_0_0#{504be32c-ccf6-4d2c-b73f-6f8b3747e22b}\r\n\r\n" +
            "Zylafaun.exe [8360]\r\n  Connected to 1 endpoints:\r\n" +
            "    \\\\?\\swd#mmdevapi#midiu_bloop_mycable_1_0#{6dc23320-ab33-4ce4-80d4-bbb3ebbf2814} x1\r\n";

        public void Dispose() => KontaktPresence.SetReady(false);

        private static Composition NewPiece()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            comp.MarkSaved();
            return comp;
        }

        [Fact]
        public void KontaktAtTheFarEndOfTheCableIsListening()
            => Assert.True(KontaktPresence.IsListening(Report, new HashSet<int> { 12860 }, new[] { Cable }));

        [Fact]
        public void AProgramThatSendsToTheCableIsNotListening()
            => Assert.False(KontaktPresence.IsListening(Report, new HashSet<int> { 8360 }, new[] { Cable }));

        [Theory]
        [InlineData(@"\\?\swd#midisrv#midiu_bloop_my#{e7cce071-3c03-423f-88d3-f1045d02552b}")]
        [InlineData(@"\\?\swd#midisrv#midiu_gmsynth_gm1#{e7cce071-3c03-423f-88d3-f1045d02552b}")]
        [InlineData("")]
        public void KontaktOnAnotherCableIsNotListening(string outputPath)
            => Assert.False(KontaktPresence.IsListening(Report, new HashSet<int> { 12860 }, new[] { outputPath }));

        [Fact]
        public void KontaktRunningWithNoConnectionIsNotListening()
            => Assert.False(KontaktPresence.IsListening(Report, new HashSet<int> { 99 }, new[] { Cable }));

        [Fact]
        public void WhileKontaktIsReadyMidiOutIsOnAndSoundfontOffAndThePieceIsUntouched()
        {
            var comp = NewPiece();
            Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: false), PlaybackOutputs.InEffect(comp));

            KontaktPresence.SetReady(true);
            Assert.Equal(new PlaybackOutputs(Soundfont: false, MidiOut: true), PlaybackOutputs.InEffect(comp));
            Assert.True(comp.SoundfontOutputEnabled);
            Assert.False(comp.MidiOutputEnabled);
            Assert.False(comp.HasUnsavedChanges);

            KontaktPresence.SetReady(false);
            Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: false), PlaybackOutputs.InEffect(comp));
        }

        [Fact]
        public void AChoiceMadeByHandHoldsUntilKontaktClosesAndOnlyForThatPiece()
        {
            var comp = NewPiece();
            KontaktPresence.SetReady(true);

            var both = new PlaybackOutputs(Soundfont: true, MidiOut: true);
            PlaybackOutputs.ChooseByHand(comp, both);
            Assert.Equal(both, PlaybackOutputs.InEffect(comp));
            Assert.True(comp.HasUnsavedChanges);
            Assert.False(PlaybackOutputs.InEffect(NewPiece()).Soundfont);

            KontaktPresence.SetReady(false);
            Assert.Equal(both, PlaybackOutputs.InEffect(comp));
            KontaktPresence.SetReady(true);
            Assert.False(PlaybackOutputs.InEffect(comp).Soundfont);
        }

        [Fact]
        public void AChoiceMadeWithoutKontaktDoesNotHoldAgainstIt()
        {
            var comp = NewPiece();
            PlaybackOutputs.ChooseByHand(comp, new PlaybackOutputs(Soundfont: true, MidiOut: true));
            KontaktPresence.SetReady(true);
            Assert.False(PlaybackOutputs.InEffect(comp).Soundfont);
        }

        [Fact]
        public void TheDialogsTwoButtonsFollowKontaktAndAnUnchangedPairIsNotWritten() => RunOnStaThread(() =>
        {
            string settingsPath = Path.Combine(Path.GetTempPath(), $"kontakt-outputs-{Guid.NewGuid():N}.json");
            var comp = NewPiece();
            var dialog = new AudioSettingsDialog(new SharedSettingsStore(settingsPath), composition: comp);
            try
            {
                var soundfont = (ToggleButton)dialog.FindName("SoundfontOutputToggle");
                var midiOut = (ToggleButton)dialog.FindName("MidiOutputToggle");
                var saveFromUi = typeof(AudioSettingsDialog).GetMethod(
                    "SaveFromUi", BindingFlags.Instance | BindingFlags.NonPublic)!;
                Assert.Equal((true, false), (soundfont.IsChecked, midiOut.IsChecked));

                KontaktPresence.SetReady(true);
                Assert.Equal((false, true), (soundfont.IsChecked, midiOut.IsChecked));
                Assert.True((bool)saveFromUi.Invoke(dialog, new object[] { "" })!);
                Assert.False(comp.HasUnsavedChanges);

                soundfont.IsChecked = true;
                Assert.True((bool)saveFromUi.Invoke(dialog, new object[] { "" })!);
                Assert.Equal((true, true), (comp.SoundfontOutputEnabled, comp.MidiOutputEnabled));
                Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: true), PlaybackOutputs.InEffect(comp));
            }
            finally
            {
                dialog.Close();
                File.Delete(settingsPath);
            }
        });

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { EnsureApplicationResources(); body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }

        [Fact]
        public void AssetModeAlwaysPlaysTheSoundfontAlone()
        {
            KontaktPresence.SetReady(true);
            Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: false), PlaybackOutputs.InEffect(null));
        }
    }
}
