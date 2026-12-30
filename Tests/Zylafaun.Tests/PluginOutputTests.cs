using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using NAudio.Vst3;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D611: the plugin playback output. The third output toggle of a composition,
    /// the plugin's sound added to the soundfont engine's, and what the output does while no
    /// plugin is loaded. No test here loads a plugin; <see cref="PluginOutputProbe"/> does,
    /// with a plugin of this computer, when it is asked to.
    /// </summary>
    public sealed class PluginOutputTests : IDisposable
    {
        public void Dispose()
        {
            KontaktPresence.SetReady(false);
            PluginInstrumentOutput.Instance.Want(null);
        }

        private static Composition NewPiece()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            comp.MarkSaved();
            return comp;
        }

        // ── The composition's third toggle ──

        [Fact]
        public void ANewCompositionDoesNotPlayThroughThePlugin()
            => Assert.False(NewPiece().PluginOutputEnabled);

        [Fact]
        public void ThePluginToggleSurvivesTheDtoRoundTrip()
        {
            var comp = NewPiece();
            comp.PluginOutputEnabled = true;

            Assert.True(CompositionMapper.FromDto(CompositionMapper.ToDto(comp)).PluginOutputEnabled);
        }

        [Fact]
        public void APieceThatDoesNotUseThePluginHoldsNoValueForItInItsFile()
            => Assert.Null(CompositionMapper.ToDto(NewPiece()).PluginOutputEnabled);

        [Fact]
        public void AFileWithNoValueForThePluginLoadsWithItOff()
        {
            var dto = CompositionMapper.ToDto(NewPiece());
            dto.PluginOutputEnabled = null;

            Assert.False(CompositionMapper.FromDto(dto).PluginOutputEnabled);
        }

        [Fact]
        public void TogglingThePluginMarksTheCompositionUnsaved()
        {
            var comp = NewPiece();

            comp.PluginOutputEnabled = true;

            Assert.True(comp.HasUnsavedChanges);
        }

        // ── The outputs in effect ──

        [Fact]
        public void TheOutputsInEffectHoldTheCompositionsPluginToggle()
        {
            var comp = NewPiece();
            Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: false, Plugin: false), PlaybackOutputs.InEffect(comp));

            comp.PluginOutputEnabled = true;
            Assert.Equal(new PlaybackOutputs(Soundfont: true, MidiOut: false, Plugin: true), PlaybackOutputs.InEffect(comp));
        }

        [Fact]
        public void WithNoCompositionThePluginIsOff()
            => Assert.False(PlaybackOutputs.InEffect(null).Plugin);

        [Fact]
        public void KontaktRunningAsAProgramLeavesThePluginToggleAsThePieceHasIt()
        {
            var comp = NewPiece();
            comp.PluginOutputEnabled = true;
            comp.MarkSaved();

            KontaktPresence.SetReady(true);

            Assert.Equal(new PlaybackOutputs(Soundfont: false, MidiOut: true, Plugin: true), PlaybackOutputs.InEffect(comp));
            Assert.False(comp.HasUnsavedChanges);
        }

        [Fact]
        public void AChoiceOfThePluginAloneWhileKontaktIsReadyDoesNotSaveKontaktsPair()
        {
            var comp = NewPiece();
            KontaktPresence.SetReady(true);

            // What the dialog's three buttons show, with Plugin switched on by hand.
            PlaybackOutputs.ChooseByHand(comp, PlaybackOutputs.InEffect(comp) with { Plugin = true });

            Assert.True(comp.PluginOutputEnabled);
            Assert.True(comp.SoundfontOutputEnabled);
            Assert.False(comp.MidiOutputEnabled);
            // Kontakt's pair still holds: the choice was of the plugin only.
            Assert.Equal(new PlaybackOutputs(Soundfont: false, MidiOut: true, Plugin: true), PlaybackOutputs.InEffect(comp));
        }

        [Fact]
        public void AChoiceOfAllThreeIsWritten()
        {
            var comp = NewPiece();

            PlaybackOutputs.ChooseByHand(comp, new PlaybackOutputs(Soundfont: false, MidiOut: true, Plugin: true));

            Assert.Equal((false, true, true), (comp.SoundfontOutputEnabled, comp.MidiOutputEnabled, comp.PluginOutputEnabled));
        }

        [Fact]
        public void WithThePluginOnAndNoneChosenNoPluginDestinationIsGiven()
        {
            var comp = NewPiece();
            comp.PluginOutputEnabled = true;
            comp.SoundfontOutputEnabled = false;
            PluginInstrumentOutput.Instance.Want(null);

            Assert.Empty(PlaybackOutputs.SinksInEffect(comp, soundfont: null));
        }

        // ── The plugin's sound in the mix ──

        private sealed class SteadySource : IAddedMixSource
        {
            private readonly float _value;
            public SteadySource(float value) => _value = value;
            public int FramesAsked;

            public void AddInto(float[] left, float[] right, int frames)
            {
                FramesAsked += frames;
                for (int i = 0; i < frames; i++)
                {
                    left[i] += _value;
                    right[i] -= _value;
                }
            }
        }

        private sealed class FailingSource : IAddedMixSource
        {
            public void AddInto(float[] left, float[] right, int frames) => throw new InvalidOperationException("the plugin failed");
        }

        [Fact]
        public void TheAddedSourceIsAddedAfterTheMasterLevel()
        {
            float[] left = { 0.5f, 0.5f, 9f }, right = { 0.25f, 0.25f, 9f };
            var block = new float[4];
            var source = new SteadySource(0.125f);

            SoundfontPlayer.FinishBlock(left, right, 2, master: 0.5f, source, block);

            // The stops at half their level, the source at its own.
            Assert.Equal(new[] { 0.375f, 0f, 0.375f, 0f }, block);
            Assert.Equal(2, source.FramesAsked);
        }

        [Fact]
        public void WithNoAddedSourceTheBlockIsTheStopsAtTheMasterLevel()
        {
            float[] left = { 0.5f, -0.5f }, right = { 1f, 0f };
            var block = new float[4];

            SoundfontPlayer.FinishBlock(left, right, 2, master: 0.5f, added: null, block);

            Assert.Equal(new[] { 0.25f, 0.5f, -0.25f, 0f }, block);
        }

        [Fact]
        public void TheSumOfStopsAndAddedSourceIsLimitedToFullScale()
        {
            float[] left = { 0.9f }, right = { -0.9f };
            var block = new float[2];

            SoundfontPlayer.FinishBlock(left, right, 1, master: 1f, new SteadySource(0.5f), block);

            Assert.Equal(new[] { 1f, -1f }, block);
        }

        [Fact]
        public void AnAddedSourceThatFailsLeavesTheStopsSounding()
        {
            float[] left = { 0.5f }, right = { 0.5f };
            var block = new float[2];

            SoundfontPlayer.FinishBlock(left, right, 1, master: 1f, new FailingSource(), block);

            Assert.Equal(new[] { 0.5f, 0.5f }, block);
        }

        // ── The output with no plugin loaded ──

        [Theory]
        [InlineData(0, 0)]
        [InlineData(15, 15)]
        public void TheFirstSixteenSoundingChannelsAreThePluginsOwn(int soundingChannel, int pluginChannel)
            => Assert.Equal(pluginChannel, PluginInstrumentOutput.PluginChannelOf(soundingChannel));

        [Theory]
        [InlineData(16)]
        [InlineData(47)]
        [InlineData(-1)]
        public void AStaffNumberedSeventeenOrMoreHasNoChannelOfThePlugin(int soundingChannel)
            => Assert.Null(PluginInstrumentOutput.PluginChannelOf(soundingChannel));

        [Fact]
        public void WithNoPluginLoadedTheOutputTakesEveryCallAndAddsNoSound()
        {
            var output = PluginInstrumentOutput.Instance;
            output.Want(null);
            Assert.False(output.IsLoaded);

            output.NoteOn(0, 60, 100);
            output.KeyPressure(0, 60, 64);
            output.ModWheel(0, 64);
            output.Expression(0, 100);
            output.NoteOff(0, 60);
            output.NoteOn(47, 200, 300);
            output.AllNotesOff();

            float[] left = { 0.5f }, right = { 0.5f };
            ((IAddedMixSource)output).AddInto(left, right, 1);
            Assert.Equal((0.5f, 0.5f), (left[0], right[0]));
            Assert.False(output.EnsureLoaded());
            Assert.False(output.SoundThrough(null));
        }

        [Fact]
        public void APluginFileThatIsNotThereIsNotLoadedAndTheReasonIsKept()
        {
            var output = PluginInstrumentOutput.Instance;
            string missing = Path.Combine(Path.GetTempPath(), $"no-such-plugin-{Guid.NewGuid():N}.vst3");

            output.Want(missing);

            Assert.Equal(missing, output.WantedPath);
            Assert.False(output.EnsureLoaded());
            Assert.False(output.IsLoaded);
            Assert.NotNull(output.LoadError);

            // Naming no plugin forgets the failure.
            output.Want(null);
            Assert.Null(output.WantedPath);
            Assert.Null(output.LoadError);
        }

        // ── Notes outside an instrument's range ──

        private sealed class EngineSink : IPlaybackNoteSink
        {
            public void NoteOn(int channel, int pitch, int velocity) { }
            public void NoteOff(int channel, int pitch) { }
            public void KeyPressure(int channel, int pitch, int pressure) { }
        }

        [Fact]
        public void NotesArePassedOnlyWhereAnInstrumentOutsideTheProgramSounds()
        {
            Assert.Null(OutOfRangeNotePassing.For(Array.Empty<IPlaybackNoteSink>()));
            Assert.Null(OutOfRangeNotePassing.For(new IPlaybackNoteSink[] { new EngineSink() }));
            Assert.NotNull(OutOfRangeNotePassing.For(new IPlaybackNoteSink[] { PluginInstrumentOutput.Instance }));
        }

        // ── The Audio/MIDI window ──

        [Fact]
        public void TheWindowsPluginButtonWritesTheCompositionsToggleAndNoPluginIsChosenAtFirst() => RunOnStaThread(() =>
        {
            string settingsPath = Path.Combine(Path.GetTempPath(), $"plugin-output-{Guid.NewGuid():N}.json");
            var comp = NewPiece();
            var store = new SharedSettingsStore(settingsPath);
            var dialog = new AudioSettingsDialog(store, composition: comp);
            try
            {
                var plugin = (ToggleButton)dialog.FindName("PluginOutputToggle");
                var list = (Zylafaun.Views.Controls.DropList)dialog.FindName("PluginInstrumentList");
                var saveFromUi = typeof(AudioSettingsDialog).GetMethod(
                    "SaveFromUi", BindingFlags.Instance | BindingFlags.NonPublic)!;

                Assert.False(plugin.IsChecked);
                Assert.True(plugin.IsEnabled);
                Assert.Equal(0, list.SelectedIndex);   // "(none)"

                Assert.True((bool)saveFromUi.Invoke(dialog, new object[] { "" })!);
                Assert.False(comp.HasUnsavedChanges);

                plugin.IsChecked = true;
                Assert.True((bool)saveFromUi.Invoke(dialog, new object[] { "" })!);
                Assert.True(comp.PluginOutputEnabled);
                Assert.True(comp.SoundfontOutputEnabled);
                Assert.Null(dialog.Settings.PluginInstrumentPath);
            }
            finally
            {
                dialog.Close();
                File.Delete(settingsPath);
            }
        });

        [Fact]
        public void AChosenPluginWhoseFileIsGoneStaysChosenAndIsShownAsNotPresent() => RunOnStaThread(() =>
        {
            string settingsPath = Path.Combine(Path.GetTempPath(), $"plugin-output-{Guid.NewGuid():N}.json");
            string missing = Path.Combine(Path.GetTempPath(), $"Gone {Guid.NewGuid():N}.vst3");
            var store = new SharedSettingsStore(settingsPath);
            var settings = store.Load();
            settings.PluginInstrumentPath = missing;
            store.Save(settings);

            var dialog = new AudioSettingsDialog(store, composition: null);
            try
            {
                var plugin = (ToggleButton)dialog.FindName("PluginOutputToggle");
                var list = (Zylafaun.Views.Controls.DropList)dialog.FindName("PluginInstrumentList");
                var saveFromUi = typeof(AudioSettingsDialog).GetMethod(
                    "SaveFromUi", BindingFlags.Instance | BindingFlags.NonPublic)!;

                Assert.False(plugin.IsEnabled);   // no composition is open
                Assert.Contains("(not present)", list.SelectedItem!.ToString());

                Assert.True((bool)saveFromUi.Invoke(dialog, new object[] { "" })!);
                Assert.Equal(missing, dialog.Settings.PluginInstrumentPath);
                Assert.Equal(missing, PluginInstrumentOutput.Instance.WantedPath);
                Assert.False(PluginInstrumentOutput.Instance.IsLoaded);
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

        // ── The hosting package ──

        /// <summary>
        /// <see cref="Vst3ControllerRouting"/> reaches three members of NAudio.Vst3 that the
        /// package does not make public. When an update of the package renames one, this
        /// fails, and the mod wheel and Expression would reach MIDI channel 1 only: bring
        /// the three names in <see cref="Vst3ControllerRouting"/> up to date.
        /// </summary>
        [Fact]
        public void TheHostingPackageStillHasTheThreeMembersControllersByChannelRelyOn()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            var changes = typeof(Vst3Plugin).GetField(Vst3ControllerRouting.ChangesField, hidden);
            Assert.NotNull(changes);
            Assert.Equal(typeof(ConcurrentQueue<(long, uint, double)>), changes!.FieldType);

            Assert.NotNull(typeof(Vst3Plugin).GetField(Vst3ControllerRouting.ControllerField, hidden));

            var targetSample = typeof(Vst3Plugin).GetMethod(Vst3ControllerRouting.TargetSampleMethod, hidden, new[] { typeof(long) });
            Assert.NotNull(targetSample);
            Assert.Equal(typeof(long), targetSample!.ReturnType);
        }

        [Fact]
        public void TheInstalledPluginsAreListedWithoutLoadingAny()
        {
            IReadOnlyList<PluginInstrumentOutput.InstalledPlugin> found = PluginInstrumentOutput.InstalledPlugins();

            Assert.All(found, plugin => Assert.False(string.IsNullOrWhiteSpace(plugin.Path)));
            Assert.False(PluginInstrumentOutput.Instance.IsLoaded);
        }
    }
}
