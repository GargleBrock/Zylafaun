using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NAudio.Midi;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D136 second amendment and D281 tenth amendment (his order 2026-12-19: "yes, correct
    /// the pressure and build the mod wheel setting"). A synthesizer outside the program,
    /// and an exported MIDI file, are given a note's own velocity and the aftertouch levels
    /// drawn; the soundfont engine is given what it always was. A channel set to the mod
    /// wheel sends its levels as controller 1 instead of key pressure.
    /// </summary>
    public class ChannelAftertouchTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static readonly ChannelAftertouch FullWheel = new(AftertouchMessage.ModWheel);

        // ── The setting ──

        [Theory]
        [InlineData(127, 0, 0)]
        [InlineData(127, 80, 80)]
        [InlineData(127, 127, 127)]
        [InlineData(21, 80, 13)]
        [InlineData(21, 90, 15)]
        [InlineData(24, 80, 15)]
        [InlineData(24, 90, 17)]
        [InlineData(64, 127, 64)]
        [InlineData(1, 127, 1)]
        public void ALevelIsSentInProportionToTheHighestValue(int highest, int level, int value)
            => Assert.Equal(value, new ChannelAftertouch(AftertouchMessage.ModWheel, highest).ModWheelValueOf(level));

        [Fact]
        public void TheSetting_IsSavedAndReadBack_ChannelByChannel()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex)
                .Select(c => c.ChannelIndex).ToList();
            comp.MarkSaved();
            Assert.True(comp.SetChannelAftertouch(surface[0], ChannelAftertouch.Default));
            Assert.False(comp.HasUnsavedChanges);
            Assert.True(comp.SetChannelAftertouch(surface[0], new ChannelAftertouch(AftertouchMessage.ModWheel, 24)));
            Assert.True(comp.HasUnsavedChanges);
            Assert.True(comp.SetChannelAftertouch(surface[1], new ChannelAftertouch(AftertouchMessage.KeyPressure, 21)));
            Assert.False(comp.SetChannelAftertouch(999, FullWheel));

            var file = CompositionMapper.ToFileDto(comp);
            string json = System.Text.Json.JsonSerializer.Serialize(file);
            Assert.Contains("\"mod-wheel\"", json);
            var restored = CompositionMapper.FromFileDto(
                System.Text.Json.JsonSerializer.Deserialize<Zylafaun.Services.Serialization.Dtos.CompositionFileDto>(json)!);

            Assert.Equal(new ChannelAftertouch(AftertouchMessage.ModWheel, 24), restored.GetChannelMetadata(surface[0])!.Aftertouch);
            Assert.Equal(new ChannelAftertouch(AftertouchMessage.KeyPressure, 21), restored.GetChannelMetadata(surface[1])!.Aftertouch);
            Assert.Equal(ChannelAftertouch.Default, restored.GetChannelMetadata(surface[2])!.Aftertouch);
        }

        // ── Playback ──

        private class EngineSink : IPlaybackNoteSink
        {
            protected readonly List<string> Sent = new();
            public void NoteOn(int channel, int pitch, int velocity) => Add($"on {channel} {pitch} v{velocity}");
            public void NoteOff(int channel, int pitch) => Add($"off {channel} {pitch}");
            public void KeyPressure(int channel, int pitch, int pressure) => Add($"pressure {channel} {pitch} {pressure}");
            protected void Add(string what) { lock (Sent) Sent.Add(what); }
            public List<string> Events { get { lock (Sent) return Sent.ToList(); } }
        }

        private sealed class OutsideSink : EngineSink, IExternalNoteSink
        {
            public void ModWheel(int channel, int value) => Add($"wheel {channel} {value}");

            // Sent at every start; not what these tests are about (ChannelExpressionTests).
            public void Expression(int channel, int value) { }
        }

        // A tick is a chronon here and half a millisecond long, so a note lasts as many
        // half milliseconds as its length says.
        private static (List<string> Engine, List<string> Outside) Play(params PlaybackNoteScheduler.NoteEvent[] notes)
        {
            var engine = new EngineSink();
            var outside = new OutsideSink();
            var sorted = notes.OrderBy(n => n.Start).ThenBy(n => n.Pitch).ToArray();
            var scheduler = new PlaybackNoteScheduler(
                new IPlaybackNoteSink[] { engine, outside }, sorted, startNoteIndex: 0, startTicks: 0,
                endTick: sorted.Max(n => n.End) + 20, baseMsPerTick: 0.5, baseTempoBpm: 120, ticksPerQuarter: 480,
                tempoMap: null, tempoMapStepTicks: 1, velocityCeiling: 100);
            scheduler.Start();
            var watch = Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            Assert.True(scheduler.Finished);
            return (engine.Events, outside.Events);
        }

        // A note whose level goes at once to `level` and stays there.
        private static PlaybackNoteScheduler.NoteEvent Curved(int channel, int pitch, int velocity, long start, long end,
            int level, ChannelAftertouch? aftertouch = null)
        {
            var note = new ZyNote((ulong)start, (ulong)(end - start), pitch, velocity);
            note.InsertAftertouchAnchor(1, level);
            return new(pitch, channel, velocity, start, end, AftertouchCurveSnapshot.FromNote(note, velocity), aftertouch);
        }

        private static PlaybackNoteScheduler.NoteEvent Plain(int channel, int pitch, int velocity, long start, long end,
            ChannelAftertouch? aftertouch = null)
            => new(pitch, channel, velocity, start, end, null, aftertouch);

        [Fact]
        public void KeyPressure_GoesOutsideAtTheLevelDrawn_AndToTheEngineAsBefore()
        {
            var (engine, outside) = Play(Curved(0, 60, 80, 0, 200, 100), Plain(0, 60, 70, 240, 300));

            Assert.Equal(new[] { "on 0 60 v80", "pressure 0 60 80", "pressure 0 60 100", "off 0 60",
                "pressure 0 60 0", "on 0 60 v70", "off 0 60" }, outside);

            // The engine: struck at the ceiling, 100, with the pressure first; 0 is the ceiling's
            // level, and a note with no curve has its own velocity.
            int opening = AftertouchLevels.PressureByte(80, 100);
            Assert.Equal(new[] { $"pressure 0 60 {opening}", "on 0 60 v100", "pressure 0 60 0", "off 0 60",
                "on 0 60 v70", "off 0 60" }, engine);
        }

        [Fact]
        public void PressureLeftOnAKey_IsLetGoWhenPlaybackEnds()
        {
            var (_, outside) = Play(Curved(0, 60, 80, 0, 100, 90));
            Assert.Equal("pressure 0 60 0", outside.Last());
        }

        [Fact]
        public void AModWheelChannel_MovesTheWheelBeforeEachNote_AndSendsNoPressure()
        {
            var wheel = new ChannelAftertouch(AftertouchMessage.ModWheel, 21);
            var (engine, outside) = Play(
                Plain(2, 50, 80, 0, 60, wheel), Plain(2, 52, 90, 80, 140, wheel), Plain(2, 53, 90, 160, 220, wheel));

            Assert.Equal(new[] { "wheel 2 13", "on 2 50 v80", "off 2 50", "wheel 2 15", "on 2 52 v90", "off 2 52",
                "on 2 53 v90", "off 2 53" }, outside);
            Assert.Equal(new[] { "on 2 50 v80", "off 2 50", "on 2 52 v90", "off 2 52", "on 2 53 v90", "off 2 53" }, engine);
        }

        [Fact]
        public void ACurveOnAModWheelChannel_MovesTheWheel_AndTheOtherChannelKeepsItsPressure()
        {
            var (_, outside) = Play(Curved(0, 60, 80, 0, 200, 100, FullWheel), Curved(1, 48, 70, 0, 200, 30));

            Assert.Equal(new[] { "wheel 0 80", "on 0 60 v80", "wheel 0 100", "off 0 60" },
                outside.Where(e => e.Contains(" 0 ") && !e.StartsWith("pressure 1")).ToArray());
            Assert.Equal(new[] { "on 1 48 v70", "pressure 1 48 70", "pressure 1 48 30", "off 1 48", "pressure 1 48 0" },
                outside.Where(e => e.Contains(" 1 ")).ToArray());
        }

        [Fact]
        public void TheWheelFollowsTheNoteStruckLast_AndReturnsToTheOlderOne()
        {
            var (_, outside) = Play(Plain(0, 48, 40, 0, 300, FullWheel), Plain(0, 60, 90, 100, 200, FullWheel));

            Assert.Equal(new[] { "wheel 0 40", "on 0 48 v40", "wheel 0 90", "on 0 60 v90", "off 0 60", "wheel 0 40",
                "off 0 48" }, outside);
        }

        // ── The exported file ──

        private static List<MidiEvent> ExportOneVoice(ChannelAftertouch aftertouch, params MidiExporter.ExportNote[] notes)
        {
            var layout = new MidiExporter.ExportLayout("", Array.Empty<MidiExporter.ExportMeter>(), Array.Empty<MidiExporter.ExportKey>(),
                new[] { new MidiExporter.ExportVoice(3, "Voice", Array.Empty<MidiExporter.ExportKey>()) { Aftertouch = aftertouch } });
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-aftertouch-{Guid.NewGuid():n}.mid");
            try
            {
                MidiExporter.Export(path, notes, 120, layout);
                return new MidiFile(path, strictChecking: true).Events[1].ToList();
            }
            finally { File.Delete(path); }
        }

        private static string[] Told(IEnumerable<MidiEvent> track) => track.Select(e => e switch
        {
            NoteOnEvent on when on.Velocity > 0 => $"{e.AbsoluteTime} on {on.NoteNumber} v{on.Velocity}",
            NoteEvent n when n.CommandCode == MidiCommandCode.KeyAfterTouch => $"{e.AbsoluteTime} pressure {n.NoteNumber} {n.Velocity}",
            NoteEvent n => $"{e.AbsoluteTime} off {n.NoteNumber}",
            ControlChangeEvent c => $"{e.AbsoluteTime} controller {(int)c.Controller} {c.ControllerValue}",
            _ => ""
        }).Where(s => s.Length > 0).ToArray();

        private static MidiExporter.ExportNote CurvedExport(int pitch, int velocity, ulong start, ulong length, int level)
            => new(pitch, velocity, 3, start, length)
            {
                AftertouchAnchors = new[] { new NoteAftertouchAnchor(1, level) }
            };

        [Fact]
        public void AnExportedFile_HasTheNotesOwnVelocity_AndTheLevelsDrawn()
        {
            var told = Told(ExportOneVoice(ChannelAftertouch.Default,
                CurvedExport(60, 80, 0, Q, 100), new(60, 70, 3, 2 * Q, Q)));

            Assert.Equal(new[] { "0 on 60 v80", "0 pressure 60 80", "15 pressure 60 100", "480 off 60",
                "960 pressure 60 0", "960 on 60 v70", "1440 off 60" }, told);
        }

        [Fact]
        public void AnExportedModWheelVoice_HasTheWheelBeforeTheNote_AndNoPressure()
        {
            var told = Told(ExportOneVoice(new ChannelAftertouch(AftertouchMessage.ModWheel, 64),
                CurvedExport(60, 80, 0, Q, 127), new(62, 80, 3, Q, Q), new(64, 80, 3, 2 * Q, Q)));

            Assert.Equal(new[] { "0 controller 1 40", "0 on 60 v80", "15 controller 1 64", "480 off 60",
                "480 controller 1 40", "480 on 62 v80", "960 off 62", "960 on 64 v80", "1440 off 64" },
                // A note-off and the next note's messages stand at one tick in either order.
                told.OrderBy(s => long.Parse(s.Split(' ')[0])).ThenBy(s => s.Contains(" off ") ? 0 : 1).ToArray());
        }

        [Fact]
        public void AnExportedWheel_FollowsTheNoteStruckLast()
        {
            var told = Told(ExportOneVoice(FullWheel,
                new(48, 40, 3, 0, 3 * Q), new(60, 90, 3, Q, Q)));

            Assert.Equal(new[] { "0 controller 1 40", "480 controller 1 90", "960 controller 1 40" },
                told.Where(s => s.Contains("controller")).ToArray());
        }

        [Fact]
        public void LayoutFrom_ReadsEachChannelsSetting()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex)
                .Select(c => c.ChannelIndex).ToList();
            comp.SetChannelAftertouch(surface[1], new ChannelAftertouch(AftertouchMessage.ModWheel, 21));

            var voices = MidiExporter.LayoutFrom(comp).Voices.ToDictionary(v => v.Channel, v => v.Aftertouch);
            Assert.Equal(ChannelAftertouch.Default, voices[surface[0]]);
            Assert.Equal(new ChannelAftertouch(AftertouchMessage.ModWheel, 21), voices[surface[1]]);
        }

        // ── The Channel Properties window ──

        [Fact]
        public void TheWindow_WritesTheSettingOnOk_AndNotOnCancel()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(1)!;

                var dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    Assert.Equal("Key pressure", List(dlg).SelectedItem.ToString());
                    Assert.Equal(new[] { "Key pressure", "Mod wheel", "Expression" }, List(dlg).Items.Cast<object>().Select(i => i.ToString()));
                    Assert.False(Highest(dlg).IsEnabled);
                    List(dlg).SelectedIndex = 1;
                    Assert.True(Highest(dlg).IsEnabled);
                    Highest(dlg).Value = 21;
                    Invoke(dlg, "Cancel");
                    Assert.Equal(ChannelAftertouch.Default, meta.Aftertouch);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    List(dlg).SelectedIndex = 1;
                    Highest(dlg).Value = 21;
                    Assert.Equal("21", ((TextBlock)dlg.FindName("HighestModWheelValueText")).Text);
                    Invoke(dlg, "Accept");
                    Assert.Equal(new ChannelAftertouch(AftertouchMessage.ModWheel, 21), meta.Aftertouch);
                    Assert.Equal(ChannelAftertouch.Default, comp.GetChannelMetadata(2)!.Aftertouch);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    Assert.Equal("Mod wheel", List(dlg).SelectedItem.ToString());
                    Assert.Equal(21, Highest(dlg).Value);
                    Assert.True(Highest(dlg).IsEnabled);
                }
                finally { dlg.Close(); }
            });
        }

        /// <summary>
        /// Draws the window, off the screen, with each message chosen, into the folder named by
        /// CHANNEL_PROPERTIES_PICTURE_OUT. Does nothing when that is not set.
        /// </summary>
        [Fact]
        public void Writes_pictures_of_the_window()
        {
            string? outDir = Environment.GetEnvironmentVariable("CHANNEL_PROPERTIES_PICTURE_OUT");
            if (string.IsNullOrEmpty(outDir)) return;
            Directory.CreateDirectory(outDir);
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(1)!;
                meta.Name = "Tenors";
                foreach (int message in new[] { 0, 1 })
                {
                    var dlg = new ChannelPropertiesDialog(1, meta, comp)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false,
                    };
                    dlg.Show();
                    try
                    {
                        List(dlg).SelectedIndex = message;
                        if (message == 1) Highest(dlg).Value = 21;
                        for (int i = 0; i < 8; i++)
                        {
                            var frame = new DispatcherFrame();
                            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                            Dispatcher.PushFrame(frame);
                        }
                        var root = (FrameworkElement)VisualTreeHelper.GetChild(dlg, 0);
                        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * 2), (int)Math.Ceiling(root.ActualHeight * 2),
                            192, 192, PixelFormats.Pbgra32);
                        bitmap.Render(root);
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var file = File.Create(Path.Combine(outDir, $"channel-properties-{message}.png"));
                        encoder.Save(file);
                    }
                    finally { dlg.Close(); }
                }
            });
        }

        private static ComboBox List(ChannelPropertiesDialog dlg) => (ComboBox)dlg.FindName("AftertouchMessageList");
        private static Slider Highest(ChannelPropertiesDialog dlg) => (Slider)dlg.FindName("HighestModWheelValueSlider");

        private static void Invoke(ChannelPropertiesDialog dlg, string method)
            => typeof(ChannelPropertiesDialog).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dlg, null);

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }
    }
}
