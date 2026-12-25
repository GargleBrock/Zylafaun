using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using NAudio.Midi;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 fourteenth amendment (his ruling 2026-12-22: "velocity sets inital loudness only /
    /// Changes in loudness after the initial value set by velocity should be controlled by
    /// it's aftertouch values"). A channel whose Aftertouch message is Expression sends each
    /// note's level as controller 11: its velocity before the note, its aftertouch shape after,
    /// in proportion to the channel's Expression, which is the value sent for the level 127.
    /// The mod wheel is not sent.
    /// </summary>
    public class ChannelLevelsAsExpressionTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static readonly ChannelAftertouch AsExpression = new(AftertouchMessage.Expression);

        private static List<int> Surface(Composition comp)
            => comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).ToList();

        // ── The setting ──

        [Theory]
        [InlineData(127, 100, 100)]
        [InlineData(64, 100, 50)]
        [InlineData(80, 64, 40)]
        [InlineData(127, 127, 127)]
        [InlineData(0, 127, 0)]
        public void ALevel_IsSentInProportionToTheValueForTheHighest(int level, int highest, int value)
            => Assert.Equal(value, ChannelAftertouch.InProportion(level, highest));

        [Fact]
        public void TheMessage_IsSavedAsExpression_AndReadBack()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var surface = Surface(comp);
            Assert.True(comp.SetChannelAftertouch(surface[0], AsExpression));

            string json = JsonSerializer.Serialize(CompositionMapper.ToFileDto(comp));
            Assert.Contains("\"AftertouchMessage\":\"expression\"", json);
            var restored = CompositionMapper.FromFileDto(JsonSerializer.Deserialize<CompositionFileDto>(json)!);

            Assert.Equal(AftertouchMessage.Expression, restored.GetChannelMetadata(surface[0])!.Aftertouch!.Message);
            Assert.Null(restored.GetChannelMetadata(surface[1])!.Aftertouch);
            Assert.Null(ChannelAftertouch.FromSaved(null, null));
            Assert.Equal(AftertouchMessage.KeyPressure, ChannelAftertouch.FromSaved("no-such-message", null)!.Message);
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
            public void Expression(int channel, int value) => Add($"expression {channel} {value}");
        }

        // A tick is a chronon here and half a millisecond long.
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

        private static PlaybackNoteScheduler.NoteEvent Plain(int channel, int pitch, int velocity, long start, long end, int expression)
            => new(pitch, channel, velocity, start, end, null, AsExpression, expression: expression);

        // A note whose level goes at once to `level` and stays there.
        private static PlaybackNoteScheduler.NoteEvent Curved(int channel, int pitch, int velocity, long start, long end,
            int level, int expression)
        {
            var note = new ZyNote((ulong)start, (ulong)(end - start), pitch, velocity);
            note.InsertAftertouchAnchor(1, level);
            return new(pitch, channel, velocity, start, end, AftertouchCurveSnapshot.FromNote(note, velocity), AsExpression,
                expression: expression);
        }

        [Fact]
        public void EachNote_StartsAtTheLoudnessOfItsVelocity_AndTheWheelIsNotSent()
        {
            // Expression 100: velocity 127 is sent as 100, which the start of playback has
            // already sent; velocity 64 as 50.
            var (engine, outside) = Play(Plain(2, 50, 127, 0, 60, 100), Plain(2, 52, 64, 80, 140, 100));

            Assert.Equal(new[] { "expression 2 100", "on 2 50 v127", "off 2 50", "expression 2 50", "on 2 52 v64", "off 2 52" },
                outside);
            Assert.Equal(new[] { "on 2 50 v127", "off 2 50", "on 2 52 v64", "off 2 52" }, engine);
        }

        [Fact]
        public void AfterItsStart_ANotesLoudnessFollowsItsAftertouch_AndNoKeyPressureGoesOut()
        {
            var (_, outside) = Play(Curved(0, 60, 40, 0, 200, 120, 127));

            Assert.Equal(new[] { "expression 0 127", "expression 0 40", "on 0 60 v40", "expression 0 120", "off 0 60" }, outside);
        }

        [Fact]
        public void TheLoudnessFollowsTheNoteStruckLast_AndReturnsToTheOlderOne()
        {
            var (_, outside) = Play(Plain(0, 48, 40, 0, 300, 127), Plain(0, 60, 90, 100, 200, 127));

            Assert.Equal(new[] { "expression 0 127", "expression 0 40", "on 0 48 v40", "expression 0 90", "on 0 60 v90",
                "off 0 60", "expression 0 40", "off 0 48" }, outside);
        }

        // ── The exported file ──

        private static string[] ExportOneVoice(int expression, params MidiExporter.ExportNote[] notes)
        {
            var layout = new MidiExporter.ExportLayout("", Array.Empty<MidiExporter.ExportMeter>(), Array.Empty<MidiExporter.ExportKey>(),
                new[] { new MidiExporter.ExportVoice(3, "Voice", Array.Empty<MidiExporter.ExportKey>())
                {
                    Aftertouch = AsExpression,
                    Expression = expression
                } });
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-levels-as-expression-{Guid.NewGuid():n}.mid");
            try
            {
                MidiExporter.Export(path, notes, 120, layout);
                return new MidiFile(path, strictChecking: true).Events[1].Select(e => e switch
                {
                    NoteOnEvent on when on.Velocity > 0 => $"{e.AbsoluteTime} on {on.NoteNumber} v{on.Velocity}",
                    NoteEvent n when n.CommandCode == MidiCommandCode.KeyAfterTouch => $"{e.AbsoluteTime} pressure {n.NoteNumber} {n.Velocity}",
                    NoteEvent n => $"{e.AbsoluteTime} off {n.NoteNumber}",
                    ControlChangeEvent c => $"{e.AbsoluteTime} controller {(int)c.Controller} {c.ControllerValue}",
                    _ => ""
                }).Where(s => s.Length > 0).ToArray();
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void AnExportedVoice_HoldsEachNotesLevelAsExpression_AndNoPressure()
        {
            // Expression 100: the first note starts at its velocity 80 (sent as 63) and its
            // shape takes it to 127 (100); the second starts at 64 (50).
            var curved = new MidiExporter.ExportNote(60, 80, 3, 0, Q)
            {
                AftertouchAnchors = new[] { new NoteAftertouchAnchor(1, 127) }
            };
            var told = ExportOneVoice(100, curved, new MidiExporter.ExportNote(62, 64, 3, Q, Q));

            Assert.Equal(new[] { "0 controller 11 63", "0 on 60 v80", "15 controller 11 100", "480 off 60",
                "480 controller 11 50", "480 on 62 v64", "960 off 62" }.OrderBy(s => s), told.OrderBy(s => s));
            // At one tick the controller comes before the note it is for.
            Assert.True(Array.IndexOf(told, "0 controller 11 63") < Array.IndexOf(told, "0 on 60 v80"));
            Assert.True(Array.IndexOf(told, "480 controller 11 50") < Array.IndexOf(told, "480 on 62 v64"));
        }

        // ── The Channel Properties window ──

        [Fact]
        public void TheWindow_OffersExpression_AndWritesItOnOk()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(1)!;

                var dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    var list = (ComboBox)dlg.FindName("AftertouchMessageList");
                    Assert.Equal(new[] { "Key pressure", "Mod wheel", "Expression" },
                        list.Items.Cast<object>().Select(i => i.ToString()).ToArray());
                    list.SelectedIndex = 2;
                    Assert.False(((Slider)dlg.FindName("HighestModWheelValueSlider")).IsEnabled);
                    Invoke(dlg, "Accept");
                    Assert.Equal(AftertouchMessage.Expression, meta.Aftertouch!.Message);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(1, meta, comp);
                try { Assert.Equal("Expression", ((ComboBox)dlg.FindName("AftertouchMessageList")).SelectedItem?.ToString()); }
                finally { dlg.Close(); }
            });
        }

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
