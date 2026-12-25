using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 fifteenth amendment (his order 2026-12-25: "remember the choir's aftertouch
    /// settings for every piece"). This computer keeps, for each MIDI number, the message its
    /// instrument takes aftertouch as and the highest mod wheel value. A voice of any piece has
    /// its number's setting until one is chosen for the voice itself. The sixteenth amendment
    /// (the same day: "remember a mod wheel position for each section") adds where the
    /// instrument's mod wheel stands, for a voice with no mod wheel lane.
    /// </summary>
    public class MidiInstrumentSettingsTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static readonly ChannelAftertouch Wheel24 = new(AftertouchMessage.ModWheel, 24);
        private static readonly ChannelAftertouch Wheel21 = new(AftertouchMessage.ModWheel, 21);

        private static MidiInstrumentSettings TwoInstruments()
        {
            var settings = new MidiInstrumentSettings();
            settings.Set(1, new(Wheel24));
            settings.Set(2, new(Wheel21));
            return settings;
        }

        // As his choir is set: the notes send Expression, and the mod wheel stands still.
        private static MidiInstrumentSettings WheelsStanding()
        {
            var settings = new MidiInstrumentSettings();
            settings.Set(1, new(new ChannelAftertouch(AftertouchMessage.Expression), 15));
            settings.Set(2, new(new ChannelAftertouch(AftertouchMessage.Expression), 13));
            return settings;
        }

        private static (Composition Piece, List<int> Voices) Piece(int voices)
        {
            var comp = new Composition(surfaceChannelCount: voices, initialMeasureCount: 2);
            return (comp, comp.GetSurfaceChannelsByScoreOrder().Where(StaffMidiNumbers.IsVoice)
                .Select(md => md.ChannelIndex).ToList());
        }

        // ── The settings and their file ──

        [Fact]
        public void TheSettings_AreSavedAndReadBack()
        {
            string folder = NewFolder();
            string path = MidiInstrumentSettings.PathBeside(Path.Combine(folder, "settings.json"));
            try
            {
                Assert.Empty(MidiInstrumentSettings.Load(path).ByNumber);
                var settings = TwoInstruments();
                settings.Set(48, new(new ChannelAftertouch(AftertouchMessage.Expression), 13));
                settings.Set(5, new(null, 200));    // a position alone, held within 0 to 127
                settings.Set(0, new(Wheel24));      // no such number
                settings.Set(49, new(Wheel24));
                settings.Set(3, new(Wheel24));
                settings.Set(3, MidiInstrumentSetting.None);
                settings.Save(path);

                Assert.Contains("\"mod-wheel\"", File.ReadAllText(path));
                var read = MidiInstrumentSettings.Load(path);
                Assert.Equal(new[] { 1, 2, 5, 48 }, read.ByNumber.Keys);
                Assert.Equal(new MidiInstrumentSetting(Wheel24), read.Of(1));
                Assert.Equal(new MidiInstrumentSetting(new ChannelAftertouch(AftertouchMessage.Expression), 13), read.Of(48));
                Assert.Equal(new MidiInstrumentSetting(null, 127), read.Of(5));
                Assert.Equal(MidiInstrumentSetting.None, read.Of(3));
            }
            finally { Directory.Delete(folder, recursive: true); }
        }

        [Fact]
        public void AVoiceHasItsOwnSetting_OtherwiseItsNumbers_OtherwiseKeyPressure()
        {
            var (comp, voices) = Piece(3);
            var settings = TwoInstruments();
            comp.SetChannelAftertouch(voices[1], ChannelAftertouch.Default);   // key pressure, chosen

            Assert.Equal(Wheel24, settings.AftertouchInForce(comp.GetChannelMetadata(voices[0]), 0));
            Assert.Equal(ChannelAftertouch.Default, settings.AftertouchInForce(comp.GetChannelMetadata(voices[1]), 1));
            Assert.Equal(ChannelAftertouch.Default, settings.AftertouchInForce(comp.GetChannelMetadata(voices[2]), 2));
            Assert.Equal(Wheel21, settings.AftertouchInForce(null, 1));                  // a channel of an asset
            Assert.Equal(ChannelAftertouch.Default, settings.AftertouchInForce(null, -1));
        }

        [Fact]
        public void APieceHoldsOnlyWhatWasChosenInIt()
        {
            var (comp, voices) = Piece(2);
            comp.SetChannelAftertouch(voices[1], ChannelAftertouch.Default);

            string json = JsonSerializer.Serialize(CompositionMapper.ToFileDto(comp));
            Assert.Contains("\"key-pressure\"", json);
            var restored = CompositionMapper.FromFileDto(JsonSerializer.Deserialize<CompositionFileDto>(json)!);

            Assert.Null(restored.GetChannelMetadata(voices[0])!.Aftertouch);
            Assert.Equal(ChannelAftertouch.Default, restored.GetChannelMetadata(voices[1])!.Aftertouch);
        }

        // ── What sounds and what is written ──

        [Fact]
        public void AnExportedFile_HasEachVoicesSettingInForce()
        {
            var (comp, voices) = Piece(3);
            var own = new ChannelAftertouch(AftertouchMessage.ModWheel, 90);
            comp.SetChannelAftertouch(voices[1], own);

            var written = MidiExporter.LayoutFrom(comp, TwoInstruments()).Voices.ToDictionary(v => v.Channel, v => v.Aftertouch);
            Assert.Equal(Wheel24, written[voices[0]]);
            Assert.Equal(own, written[voices[1]]);
            Assert.Equal(ChannelAftertouch.Default, written[voices[2]]);
        }

        [Fact]
        public void ASingleNote_IsSentByItsNumbersSetting_APassedOneByTheInstrumentsItGoesTo()
        {
            var (comp, voices) = Piece(1);
            var ranges = new MidiNoteRanges();
            ranges.Set(1, new MidiNoteRange(60, 82));
            ranges.Set(2, new MidiNoteRange(40, 64));
            var outside = new OutsideSink();
            var sound = new AuditionSound(new IPlaybackNoteSink[] { outside }, comp,
                new OutOfRangeNotePassing(ranges), instrumentSettings: TwoInstruments());

            sound.Strike(voices[0], 72, 127, 0);
            sound.Strike(voices[0], 50, 127, 0);   // no voice of the piece is on MIDI number 2

            Assert.Equal(new[] { "wheel 0 24", "on 0 72", "wheel 1 21", "on 1 50" },
                outside.Sent.Where(s => !s.StartsWith("expression")));
        }

        [Fact]
        public void InPlayback_APassedNoteTakesTheSettingOfTheNumberItGoesTo()
        {
            var ranges = new MidiNoteRanges();
            ranges.Set(1, new MidiNoteRange(60, 82));
            ranges.Set(2, new MidiNoteRange(40, 64));
            var notes = new[] { new PlaybackNoteScheduler.NoteEvent(50, 0, 80, 0, 10, null, Wheel24) };

            PlaybackNoteScheduler.PassOutOfRangeNotes(notes, new OutOfRangeNotePassing(ranges), TwoInstruments());

            Assert.Equal((1, Wheel21), (notes[0].MidiOutChannel, notes[0].Aftertouch));
        }

        [Fact]
        public void Play_SendsEachNoteByTheSettingInForce() => RunOnStaThread(() =>
        {
            var (comp, voices) = Piece(2);
            comp.SoundfontOutputEnabled = false;
            comp.MidiOutputEnabled = false;
            var measures = comp.Measures.ToList();
            foreach (int voice in voices)
                NotePlacement.PlaceNote(measures, comp.ChannelCount, 0, 60, new MetricLength(1), 90, voice);
            var own = new ChannelAftertouch(AftertouchMessage.Expression);
            comp.SetChannelAftertouch(voices[1], own);

            TwoInstruments().Save();   // the test run's own file (TestApplication)
            UndoRedoManager.Instance.Clear();
            var view = new PianoRollView();
            var window = new Window
            {
                Content = view, Width = 1200, Height = 700, Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
            };
            try
            {
                window.Show();
                Pump(200);
                ((PianoRollViewModel)view.DataContext).Composition = comp;
                view.LoadComposition(comp);
                Pump(200);
                typeof(PianoRollView).GetMethod("BuildPlaybackSequence", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, null);
                var notes = (IEnumerable)typeof(PianoRollView).GetField("_playbackNotes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                T Of<T>(object note, string property) => (T)note.GetType().GetProperty(property)!.GetValue(note)!;
                var sent = notes.Cast<object>().ToDictionary(n => Of<int>(n, "Channel"), n => Of<ChannelAftertouch>(n, "Aftertouch"));

                Assert.Equal(Wheel24, sent[0]);
                Assert.Equal(own, sent[1]);
            }
            finally
            {
                File.Delete(MidiInstrumentSettings.DefaultPath);
                UndoRedoManager.Instance.Clear();
                window.Close();
            }
        });

        // ── Where the mod wheel stands ──

        [Fact]
        public void InPlayback_TheWheelStandsAtItsPosition_AndTheNotesMoveOnlyTheLoudness()
        {
            var expression = new ChannelAftertouch(AftertouchMessage.Expression);
            var notes = new[]
            {
                new PlaybackNoteScheduler.NoteEvent(72, 0, 40, 0, 20, null, expression),
                new PlaybackNoteScheduler.NoteEvent(60, 1, 80, 30, 50, null, expression),
                new PlaybackNoteScheduler.NoteEvent(72, 0, 110, 60, 80, null, expression),
                new PlaybackNoteScheduler.NoteEvent(50, 2, 80, 90, 110, null, expression),   // number 3: nothing set
            };
            var sent = Play(notes, PlaybackNoteScheduler.ModWheelsAtRest(notes, WheelsStanding()));

            Assert.Equal(new[] { "wheel 0 15", "wheel 1 13" }, sent.Where(s => s.StartsWith("wheel")));
            Assert.True(sent.IndexOf("wheel 1 13") < sent.IndexOf("on 0 72"));
            Assert.True(sent.IndexOf("expression 0 110") > sent.IndexOf("on 1 60"));
        }

        [Fact]
        public void AVoicesLane_AndNotesThatMoveTheWheel_ComeBeforeThePosition()
        {
            var expression = new ChannelAftertouch(AftertouchMessage.Expression);
            var notes = new[]
            {
                new PlaybackNoteScheduler.NoteEvent(72, 0, 80, 0, 20, null, expression),
                new PlaybackNoteScheduler.NoteEvent(60, 1, 127, 0, 20, null, Wheel21),
            };
            var lanes = new List<PlaybackNoteScheduler.ModWheelLane> { new(0, 1, new[] { 90 }) };   // the voice's own lane
            lanes.AddRange(PlaybackNoteScheduler.ModWheelsAtRest(notes, WheelsStanding()));

            Assert.Equal(new[] { "wheel 0 90", "wheel 1 21" }, Play(notes, lanes).Where(s => s.StartsWith("wheel")).OrderBy(s => s));
        }

        [Fact]
        public void ASingleNote_IsSoundedWithTheWheelAtItsPosition()
        {
            var (comp, voices) = Piece(2);
            comp.SetChannelModWheelCurve(voices[1], comp.NewModWheelCurve());   // a lane at 64
            var outside = new OutsideSink();
            var sound = new AuditionSound(new IPlaybackNoteSink[] { outside }, comp, instrumentSettings: WheelsStanding());

            sound.Strike(voices[0], 72, 80, 0);
            sound.Strike(voices[1], 60, 80, 0);

            Assert.Equal(new[] { "expression 0 80", "wheel 0 15", "on 0 72", "expression 1 80", "wheel 1 64", "on 1 60" }, outside.Sent);
        }

        [Fact]
        public void AnExportedFile_BeginsWithTheWheelAtItsPosition()
        {
            var (comp, voices) = Piece(3);
            comp.SetChannelAftertouch(voices[1], Wheel21);   // its notes move the wheel

            var written = MidiExporter.LayoutFrom(comp, WheelsStanding()).Voices.ToDictionary(v => v.Channel, v => v.ModWheelLane);
            Assert.Equal(new[] { new MidiExporter.ExportControllerChange(0, 15) }, written[voices[0]]);
            Assert.Null(written[voices[1]]);
            Assert.Null(written[voices[2]]);
        }

        // Half a millisecond a tick; what the destination outside the program was sent.
        private static List<string> Play(PlaybackNoteScheduler.NoteEvent[] notes, IEnumerable<PlaybackNoteScheduler.ModWheelLane> wheels)
        {
            var outside = new OutsideSink();
            var scheduler = new PlaybackNoteScheduler(
                new IPlaybackNoteSink[] { outside }, notes, startNoteIndex: 0, startTicks: 0,
                endTick: notes.Max(n => n.End) + 20, baseMsPerTick: 0.5, baseTempoBpm: 120,
                ticksPerQuarter: 480, tempoMap: null, tempoMapStepTicks: 1, velocityCeiling: 100);
            scheduler.SetModWheelLanes(wheels);
            scheduler.Start();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            return outside.Sent;
        }

        // ── Channel Properties ──

        [Fact]
        public void ChannelProperties_ShowsTheNumbersSetting_AndWritesOnlyADifferentOne() => RunOnStaThread(() =>
        {
            var (comp, voices) = Piece(2);
            int voice = voices[0];
            var meta = comp.GetChannelMetadata(voice)!;
            comp.MarkSaved();

            void Open(string shownMessage, int shownHighest, Action<ComboBox, Slider> then)
            {
                var dlg = new ChannelPropertiesDialog(voice, meta, comp, TwoInstruments());
                try
                {
                    var list = (ComboBox)dlg.FindName("AftertouchMessageList");
                    var highest = (Slider)dlg.FindName("HighestModWheelValueSlider");
                    Assert.Equal((shownMessage, shownHighest), (list.SelectedItem.ToString(), (int)highest.Value));
                    then(list, highest);
                    typeof(ChannelPropertiesDialog).GetMethod("Accept", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dlg, null);
                }
                finally { dlg.Close(); }
            }

            Open("Mod wheel", 24, (_, _) => { });
            Assert.Null(meta.Aftertouch);              // OK alone writes nothing into the piece
            Assert.False(comp.HasUnsavedChanges);

            Open("Mod wheel", 24, (_, highest) => highest.Value = 60);
            Assert.Equal(new ChannelAftertouch(AftertouchMessage.ModWheel, 60), meta.Aftertouch);

            Open("Mod wheel", 60, (list, _) => list.SelectedIndex = 0);
            Assert.Equal(AftertouchMessage.KeyPressure, meta.Aftertouch!.Message);

            Open("Key pressure", 60, (list, highest) => { list.SelectedIndex = 1; highest.Value = 24; });
            Assert.Null(meta.Aftertouch);              // the number's own setting again
        });

        // ── Settings ▸ Audio/MIDI ──

        [Fact]
        public void TheAudioMidiWindow_ShowsAndSavesTheSettingOfTheNumberPicked() => RunOnStaThread(() =>
        {
            string folder = NewFolder();
            string settingsPath = Path.Combine(folder, "settings.json");
            string path = MidiInstrumentSettings.PathBeside(settingsPath);
            TwoInstruments().Save(path);
            var dialog = new AudioSettingsDialog(new SharedSettingsStore(settingsPath));
            try
            {
                var number = (DropList)dialog.FindName("InstrumentNumberList");
                var message = (DropList)dialog.FindName("NumberAftertouchMessageList");
                var highest = (Slider)dialog.FindName("NumberHighestModWheelValueSlider");
                var text = (TextBlock)dialog.FindName("NumberHighestModWheelValueText");
                (string?, string?, string, bool) Shown() => (number.PickedEntry?.ToString(), message.SelectedItem?.ToString(), text.Text, highest.IsEnabled);

                Assert.Equal(("1", "Mod wheel", "24", true), Shown());
                Pick(number, 0, 1);
                Assert.Equal(("2", "Mod wheel", "21", true), Shown());
                Pick(number, 0, 2);
                Assert.Equal(("3", "Key pressure", "127", false), Shown());
                message.SelectedIndex = 1;
                highest.Value = 30;
                Assert.Equal(("3", "Mod wheel", "30", true), Shown());
                Pick(number, 0, 0);
                Assert.Equal(("1", "Mod wheel", "24", true), Shown());
                highest.Value = 127;
                message.SelectedIndex = 0;
                Pick(number, 0, 2);
                Assert.Equal(("3", "Mod wheel", "30", true), Shown());

                Assert.Equal(TwoInstruments().ByNumber, MidiInstrumentSettings.Load(path).ByNumber);   // not before OK
                typeof(AudioSettingsDialog).GetMethod("SaveInstrumentRows", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dialog, null);
                var saved = MidiInstrumentSettings.Load(path);
                Assert.Equal(new[] { 2, 3 }, saved.ByNumber.Keys);   // key pressure in full: no setting
                Assert.Equal(new MidiInstrumentSetting(new ChannelAftertouch(AftertouchMessage.ModWheel, 30)), saved.Of(3));
            }
            finally
            {
                dialog.Close();
                Directory.Delete(folder, recursive: true);
            }
        });

        [Fact]
        public void TheAudioMidiWindow_ShowsAndSavesTheModWheelPosition() => RunOnStaThread(() =>
        {
            string folder = NewFolder();
            string settingsPath = Path.Combine(folder, "settings.json");
            string path = MidiInstrumentSettings.PathBeside(settingsPath);
            WheelsStanding().Save(path);
            var dialog = new AudioSettingsDialog(new SharedSettingsStore(settingsPath));
            try
            {
                var number = (DropList)dialog.FindName("InstrumentNumberList");
                var message = (DropList)dialog.FindName("NumberAftertouchMessageList");
                var check = (CheckBox)dialog.FindName("NumberModWheelPositionCheck");
                var position = (Slider)dialog.FindName("NumberModWheelPositionSlider");
                var text = (TextBlock)dialog.FindName("NumberModWheelPositionText");
                (bool?, string, bool) Shown() => (check.IsChecked, text.Text, position.IsEnabled);
                void Click(bool on) { check.IsChecked = on; check.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }

                Assert.Equal((true, "15", true), Shown());
                position.Value = 20;
                Pick(number, 0, 1);
                Assert.Equal((true, "13", true), Shown());
                Click(false);
                Assert.Equal((false, "64", false), Shown());
                Pick(number, 0, 2);
                Click(true);
                position.Value = 0;
                Assert.Equal((true, "0", true), Shown());
                message.SelectedIndex = 1;                       // the notes move the wheel
                Assert.False(check.IsEnabled || position.IsEnabled);
                message.SelectedIndex = 0;

                typeof(AudioSettingsDialog).GetMethod("SaveInstrumentRows", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dialog, null);
                var saved = MidiInstrumentSettings.Load(path);
                var expression = new ChannelAftertouch(AftertouchMessage.Expression);
                Assert.Equal(new MidiInstrumentSetting(expression, 20), saved.Of(1));
                Assert.Equal(new MidiInstrumentSetting(expression), saved.Of(2));
                Assert.Equal(new MidiInstrumentSetting(null, 0), saved.Of(3));
            }
            finally
            {
                dialog.Close();
                Directory.Delete(folder, recursive: true);
            }
        });

        /// <summary>
        /// Draws the Audio/MIDI window with its MIDI part open, off the screen, into the folder
        /// named by AUDIO_MIDI_PICTURE_OUT. Does nothing when that is not set.
        /// </summary>
        [Fact]
        public void Writes_a_picture_of_the_audio_midi_window()
        {
            string? outDir = Environment.GetEnvironmentVariable("AUDIO_MIDI_PICTURE_OUT");
            if (string.IsNullOrEmpty(outDir)) return;
            Directory.CreateDirectory(outDir);
            RunOnStaThread(() =>
            {
                string folder = NewFolder();
                string settingsPath = Path.Combine(folder, "settings.json");
                WheelsStanding().Save(MidiInstrumentSettings.PathBeside(settingsPath));
                var dialog = new AudioSettingsDialog(new SharedSettingsStore(settingsPath))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false
                };
                dialog.Show();
                try
                {
                    ((DropdownBar)dialog.FindName("MidiBar")).IsOpen = true;
                    Pump(1500);
                    var root = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * 2), (int)Math.Ceiling(root.ActualHeight * 2),
                        192, 192, PixelFormats.Pbgra32);
                    bitmap.Render(root);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var file = File.Create(Path.Combine(outDir, "audio-midi.png"));
                    encoder.Save(file);
                }
                finally
                {
                    dialog.Close();
                    Directory.Delete(folder, recursive: true);
                }
            });
        }

        // ── Helpers ──

        private static string NewFolder()
            => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"aftertouch-{Guid.NewGuid():N}")).FullName;

        private sealed class OutsideSink : IExternalNoteSink
        {
            public List<string> Sent { get; } = new();
            public void NoteOn(int channel, int pitch, int velocity) => Sent.Add($"on {channel} {pitch}");
            public void NoteOff(int channel, int pitch) => Sent.Add($"off {channel} {pitch}");
            public void KeyPressure(int channel, int pitch, int pressure) => Sent.Add($"pressure {channel} {pitch} {pressure}");
            public void ModWheel(int channel, int value) => Sent.Add($"wheel {channel} {value}");
            public void Expression(int channel, int value) => Sent.Add($"expression {channel} {value}");
        }

        // Picks an entry of a list's group as a click does, and lets the list report it.
        private static void Pick(DropList list, int group, int entry)
        {
            var submenu = (DropListSubmenu)list.Items[group];
            typeof(DropList).GetMethod("PickSubmenuEntry", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(list, new[] { submenu, submenu.Entries[entry] });
            list.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        private static void Pump(int ms)
        {
            var until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
