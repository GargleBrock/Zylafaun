using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using NAudio.Midi;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 thirteenth amendment (his order 2026-12-22: "add controller 11 to the channel
    /// settings"). Each channel has an Expression, 1 to 127, saved with the piece; it is sent
    /// to the channel's instrument over MIDI out when playback starts, and an exported MIDI
    /// file holds it at the start of the channel's track when it is below 127.
    /// </summary>
    public class ChannelExpressionTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static List<int> Surface(Composition comp)
            => comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).ToList();

        // ── The setting ──

        [Fact]
        public void AChannelStartsAtFull_AndIsKeptBetweenOneAnd127()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var meta = comp.GetChannelMetadata(Surface(comp)[0])!;
            Assert.Equal(127, meta.Expression);
            meta.Expression = 0;
            Assert.Equal(1, meta.Expression);
            meta.Expression = 200;
            Assert.Equal(127, meta.Expression);
        }

        [Fact]
        public void TheSetting_IsSavedAndReadBack_ChannelByChannel()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
            var surface = Surface(comp);
            comp.MarkSaved();
            Assert.True(comp.SetChannelExpression(surface[0], 127));
            Assert.False(comp.HasUnsavedChanges);
            Assert.True(comp.SetChannelExpression(surface[0], 90));
            Assert.True(comp.HasUnsavedChanges);
            Assert.True(comp.SetChannelExpression(surface[1], 64));
            Assert.False(comp.SetChannelExpression(999, 64));

            var file = CompositionMapper.ToFileDto(comp);
            string json = System.Text.Json.JsonSerializer.Serialize(file);
            Assert.Contains("\"Expression\":90", json);
            var restored = CompositionMapper.FromFileDto(
                System.Text.Json.JsonSerializer.Deserialize<Zylafaun.Services.Serialization.Dtos.CompositionFileDto>(json)!);

            Assert.Equal(90, restored.GetChannelMetadata(surface[0])!.Expression);
            Assert.Equal(64, restored.GetChannelMetadata(surface[1])!.Expression);
            Assert.Equal(127, restored.GetChannelMetadata(surface[2])!.Expression);
        }

        [Fact]
        public void AChannelAtFull_WritesNothingInTheFile()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var meta = comp.GetChannelMetadata(Surface(comp)[0])!;
            Assert.Null(CompositionMapper.ToDto(meta).Expression);
            meta.Expression = 100;
            Assert.Equal(100, CompositionMapper.ToDto(meta).Expression);
        }

        // ── Playback ──

        private class EngineSink : IPlaybackNoteSink
        {
            protected readonly List<string> Sent = new();
            public void NoteOn(int channel, int pitch, int velocity) => Add($"on {channel} {pitch}");
            public void NoteOff(int channel, int pitch) => Add($"off {channel} {pitch}");
            public void KeyPressure(int channel, int pitch, int pressure) { }
            protected void Add(string what) { lock (Sent) Sent.Add(what); }
            public List<string> Events { get { lock (Sent) return Sent.ToList(); } }
        }

        private sealed class OutsideSink : EngineSink, IExternalNoteSink
        {
            public void ModWheel(int channel, int value) => Add($"wheel {channel} {value}");
            public void Expression(int channel, int value) => Add($"expression {channel} {value}");
        }

        // Half a millisecond a tick.
        private static (List<string> Engine, List<string> Outside) Play(bool withEngine, MidiNoteRanges? ranges,
            params PlaybackNoteScheduler.NoteEvent[] notes)
        {
            var engine = new EngineSink();
            var outside = new OutsideSink();
            var sorted = notes.OrderBy(n => n.Start).ThenBy(n => n.Pitch).ToArray();
            if (ranges != null) PlaybackNoteScheduler.PassOutOfRangeNotes(sorted, new OutOfRangeNotePassing(ranges));
            var sinks = withEngine ? new IPlaybackNoteSink[] { engine, outside } : new IPlaybackNoteSink[] { engine };
            var scheduler = new PlaybackNoteScheduler(
                sinks, sorted, startNoteIndex: 0, startTicks: 0,
                endTick: sorted.Max(n => n.End) + 20, baseMsPerTick: 0.5, baseTempoBpm: 120, ticksPerQuarter: 480,
                tempoMap: null, tempoMapStepTicks: 1, velocityCeiling: 100);
            scheduler.Start();
            var watch = Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            Assert.True(scheduler.Finished);
            return (engine.Events, outside.Events);
        }

        private static PlaybackNoteScheduler.NoteEvent Note(int channel, int pitch, long start, long end, int expression)
            => new(pitch, channel, 80, start, end, null, null, expression: expression);

        [Fact]
        public void EachChannel_IsSentItsExpression_BeforeAnyNote_AndTheEngineNothing()
        {
            var (engine, outside) = Play(true, null,
                Note(0, 72, 0, 60, 127), Note(2, 55, 0, 60, 90), Note(2, 57, 80, 140, 90), Note(3, 43, 100, 160, 64));

            var beforeTheFirstNote = outside.TakeWhile(e => !e.StartsWith("on ")).ToList();
            Assert.Equal(new[] { "expression 0 127", "expression 2 90", "expression 3 64" }, beforeTheFirstNote.OrderBy(e => e));
            Assert.Equal(3, outside.Count(e => e.StartsWith("expression")));
            Assert.DoesNotContain(engine, e => e.StartsWith("expression"));
        }

        [Fact]
        public void APassedNote_TakesTheExpressionOfTheChannelItGoesTo()
        {
            var ranges = new MidiNoteRanges();
            ranges.Set(2, new MidiNoteRange(52, 76));   // altos, sounding channel 1
            ranges.Set(3, new MidiNoteRange(48, 68));   // tenors, sounding channel 2
            // The tenors' 72 goes to the altos, which keep their own 70; the tenors, sent no
            // note, are sent nothing.
            var (_, outside) = Play(true, ranges,
                Note(2, 72, 0, 60, 100), Note(1, 64, 0, 60, 70));

            Assert.Equal(new[] { "expression 1 70" }, outside.Where(e => e.StartsWith("expression")).ToArray());
            Assert.Contains("on 1 72", outside);
        }

        [Fact]
        public void WithNoMidiOut_NothingIsSent()
        {
            var (engine, outside) = Play(false, null, Note(0, 60, 0, 60, 90));
            Assert.Empty(outside);
            Assert.Equal(new[] { "on 0 60", "off 0 60" }, engine);
        }

        // ── The exported file ──

        private static List<MidiEvent> ExportOneVoice(int expression)
        {
            var layout = new MidiExporter.ExportLayout("", Array.Empty<MidiExporter.ExportMeter>(), Array.Empty<MidiExporter.ExportKey>(),
                new[] { new MidiExporter.ExportVoice(3, "Voice", Array.Empty<MidiExporter.ExportKey>()) { Expression = expression } });
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-expression-{Guid.NewGuid():n}.mid");
            try
            {
                MidiExporter.Export(path, new[] { new MidiExporter.ExportNote(60, 80, 3, Q, Q) }, 120, layout);
                return new MidiFile(path, strictChecking: true).Events[1].ToList();
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void AnExportedVoice_HoldsItsExpressionAtTheStart_WhenBelowFull()
        {
            var controllers = ExportOneVoice(90).OfType<ControlChangeEvent>().ToList();
            var expression = Assert.Single(controllers);
            Assert.Equal(MidiController.Expression, expression.Controller);
            Assert.Equal(90, expression.ControllerValue);
            Assert.Equal(0, expression.AbsoluteTime);
            Assert.Equal(3, expression.Channel);

            Assert.Empty(ExportOneVoice(127).OfType<ControlChangeEvent>());
        }

        [Fact]
        public void LayoutFrom_ReadsEachChannelsExpression()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var surface = Surface(comp);
            comp.SetChannelExpression(surface[1], 70);

            var voices = MidiExporter.LayoutFrom(comp).Voices.ToDictionary(v => v.Channel, v => v.Expression);
            Assert.Equal(127, voices[surface[0]]);
            Assert.Equal(70, voices[surface[1]]);
        }

        // ── The Channel Properties window ──

        [Fact]
        public void TheWindow_WritesTheExpressionOnOk_AndNotOnCancel()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(1)!;

                var dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    Assert.Equal(127, ExpressionSliderOf(dlg).Value);
                    Assert.True(ExpressionSliderOf(dlg).IsEnabled);
                    ExpressionSliderOf(dlg).Value = 80;
                    Assert.Equal("80", ((TextBlock)dlg.FindName("ExpressionText")).Text);
                    Invoke(dlg, "Cancel");
                    Assert.Equal(127, meta.Expression);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(1, meta, comp);
                try
                {
                    ExpressionSliderOf(dlg).Value = 80;
                    Invoke(dlg, "Accept");
                    Assert.Equal(80, meta.Expression);
                    Assert.Equal(127, comp.GetChannelMetadata(2)!.Expression);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(1, meta, comp);
                try { Assert.Equal(80, ExpressionSliderOf(dlg).Value); }
                finally { dlg.Close(); }
            });
        }

        private static Slider ExpressionSliderOf(ChannelPropertiesDialog dlg) => (Slider)dlg.FindName("ExpressionSlider");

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
