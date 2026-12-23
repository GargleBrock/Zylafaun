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
using Zylafaun.Models.Curves;
using Zylafaun.Services;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 fourteenth amendment, the tone half (his "Yes, go with 3D." and "5a.", 2026-12-22):
    /// a voice can have a mod wheel lane of its own, whose curve is held by the voice's own
    /// channel and saved with its other settings. The curve is sent over MIDI out and written in
    /// an exported file as the mod wheel, 0 to 127, and while it is there the voice's notes do
    /// not move the wheel.
    /// </summary>
    public class ChannelModWheelLaneTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static List<int> Surface(Composition comp)
            => comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).ToList();

        // ── The curve on the voice's channel ──

        [Fact]
        public void ANewCurve_IsFlatAt64_FromTheFirstBarToTheEndOfTheLast()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 3);
            var curve = comp.NewModWheelCurve();

            Assert.Equal(2, curve.Anchors.Count);
            Assert.Equal(StartPositionEx.Create(1, 1, 0, 1), curve.Domain.Start);
            Assert.Equal(StartPositionEx.Create(4, 1, 0, 1), curve.Domain.End);
            Assert.All(curve.Anchors, a => Assert.Equal(64, ModWheelCurveSampler.ValueOf(a.Y)));
            Assert.Equal(CurveSegmentKind.Linear, curve.Segments.Single().Kind);
        }

        [Fact]
        public void GivingAndTakingTheCurve_IsAnEdit_AndIsAnnouncedWithTheChannel()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            int voice = Surface(comp)[1];
            var announced = new List<int>();
            comp.ModWheelCurveChanged += (_, ch) => announced.Add(ch);
            comp.MarkSaved();

            var curve = comp.NewModWheelCurve();
            Assert.True(comp.SetChannelModWheelCurve(voice, curve));
            Assert.Same(curve, comp.GetChannelMetadata(voice)!.ModWheelCurve);
            Assert.True(comp.HasUnsavedChanges);

            comp.MarkSaved();
            Assert.True(comp.SetChannelModWheelCurve(voice, null));
            Assert.Null(comp.GetChannelMetadata(voice)!.ModWheelCurve);
            Assert.True(comp.HasUnsavedChanges);

            Assert.False(comp.SetChannelModWheelCurve(999, comp.NewModWheelCurve()));
            Assert.Equal(new[] { voice, voice }, announced);
        }

        [Fact]
        public void DrawingInTheCurve_IsAnEditOfTheComposition_AndAfterRemovalIsNot()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            int voice = Surface(comp)[0];
            var curve = comp.NewModWheelCurve();
            comp.SetChannelModWheelCurve(voice, curve);

            comp.MarkSaved();
            curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[1].Position, 1.0));
            Assert.True(comp.HasUnsavedChanges);

            comp.SetChannelModWheelCurve(voice, null);
            comp.MarkSaved();
            curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[1].Position, 0.0));
            Assert.False(comp.HasUnsavedChanges);
        }

        [Fact]
        public void TheCurve_IsSavedWithItsVoice_AndReadBackDrawnAsItWas()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            var surface = Surface(comp);
            var curve = comp.NewModWheelCurve();
            curve.InsertAnchor(StartPositionEx.Create(2, 1, 0, 1), 100 / 127.0);
            comp.SetChannelModWheelCurve(surface[0], curve);

            string json = JsonSerializer.Serialize(CompositionMapper.ToFileDto(comp));
            Assert.Contains("\"ModWheelCurve\"", json);
            var restored = CompositionMapper.FromFileDto(JsonSerializer.Deserialize<CompositionFileDto>(json)!);

            var read = restored.GetChannelMetadata(surface[0])!.ModWheelCurve;
            Assert.NotNull(read);
            Assert.Equal(curve.Anchors.Select(a => (a.Position, ModWheelCurveSampler.ValueOf(a.Y))),
                read!.Anchors.Select(a => (a.Position, ModWheelCurveSampler.ValueOf(a.Y))));
            Assert.Null(restored.GetChannelMetadata(surface[1])!.ModWheelCurve);

            // The read curve's edits are edits of the composition it was read into.
            restored.MarkSaved();
            read.SetAnchor(0, new MeteredAnchor(read.Anchors[0].Position, 0.0));
            Assert.True(restored.HasUnsavedChanges);
        }

        [Fact]
        public void BarsAddedAtTheEnd_CarryTheCurveOnFlat_AndLeaveASavedPieceSaved()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            int voice = Surface(comp)[0];
            var curve = comp.NewModWheelCurve(30);
            curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[1].Position, 90 / 127.0));
            comp.SetChannelModWheelCurve(voice, curve);
            comp.AddMeasure();
            comp.AddMeasure();
            comp.MarkSaved();

            comp.FitModWheelCurvesToMeasures();

            Assert.False(comp.HasUnsavedChanges);
            Assert.Equal(StartPositionEx.Create(4, 1, 0, 1), curve.Domain.End);
            Assert.Equal(3, curve.Anchors.Count);
            Assert.Equal(StartPositionEx.Create(4, 1, 0, 1), curve.Anchors[^1].Position);
            Assert.Equal(90, ModWheelCurveSampler.ValueOf(curve.Anchors[^1].Y));
            // What was drawn is unchanged.
            Assert.Equal(30, ModWheelCurveSampler.ValueOf(curve.Evaluate(StartPositionEx.Create(1, 1, 0, 1))));
            Assert.Equal(90, ModWheelCurveSampler.ValueOf(curve.Evaluate(StartPositionEx.Create(3, 1, 0, 1))));
        }

        // ── Reading the curve as wheel values ──

        [Theory]
        [InlineData(0.0, 0)]
        [InlineData(1.0, 127)]
        [InlineData(-0.5, 0)]
        [InlineData(1.5, 127)]
        [InlineData(64 / 127.0, 64)]
        public void AHeight_IsAWheelValue(double height, int value)
            => Assert.Equal(value, ModWheelCurveSampler.ValueOf(height));

        [Fact]
        public void TheCurve_IsReadAtEvenSteps_AndItsChangesFromTheStart()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var curve = comp.NewModWheelCurve(0);
            curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[1].Position, 1.0));
            comp.AttachTimeRuler(curve);

            var values = ModWheelCurveSampler.Values(comp, curve, comp.TotalDuration);
            Assert.Equal((int)(comp.TotalDuration / ModWheelCurveSampler.StepChronons) + 1, values.Length);
            Assert.Equal(0, values[0]);
            Assert.Equal(127, values[^1]);
            for (int i = 1; i < values.Length; i++) Assert.True(values[i] >= values[i - 1]);

            var changes = ModWheelCurveSampler.Changes(comp, curve, comp.TotalDuration);
            Assert.Equal((0UL, 0), changes[0]);
            Assert.Equal(127, changes[^1].Value);
            for (int i = 1; i < changes.Count; i++) Assert.NotEqual(changes[i - 1].Value, changes[i].Value);
        }

        [Fact]
        public void PlaybackGetsALaneForEachVoiceWithACurve_OnItsSoundingChannel()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
            var surface = Surface(comp);
            comp.SetChannelModWheelCurve(surface[1], comp.NewModWheelCurve(40));

            var lanes = ModWheelCurveSampler.LanesForPlayback(comp, (long)comp.TotalDuration);

            var lane = Assert.Single(lanes);
            Assert.Equal(StaffMidiNumbers.SoundingChannels(comp)[surface[1]], lane.Channel);
            Assert.Equal((long)ModWheelCurveSampler.StepChronons, lane.StepTicks);
            Assert.All(lane.Values, v => Assert.Equal(40, v));
            Assert.Equal(40, lane.ValueAt(long.MaxValue / 2));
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

        private static readonly ChannelAftertouch AsModWheel = new(AftertouchMessage.ModWheel);

        // A tick is a chronon here and half a millisecond long. The Expression sent at the
        // start of playback is left out of what is returned.
        private static List<string> Play(IEnumerable<PlaybackNoteScheduler.ModWheelLane> lanes,
            params PlaybackNoteScheduler.NoteEvent[] notes)
        {
            var outside = new OutsideSink();
            var sorted = notes.OrderBy(n => n.Start).ThenBy(n => n.Pitch).ToArray();
            var scheduler = new PlaybackNoteScheduler(
                new IPlaybackNoteSink[] { new EngineSink(), outside }, sorted, startNoteIndex: 0, startTicks: 0,
                endTick: sorted.Max(n => n.End) + 20, baseMsPerTick: 0.5, baseTempoBpm: 120, ticksPerQuarter: 480,
                tempoMap: null, tempoMapStepTicks: 1, velocityCeiling: 100);
            scheduler.SetModWheelLanes(lanes);
            scheduler.Start();
            var watch = Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            Assert.True(scheduler.Finished);
            return outside.Events.Where(e => !e.StartsWith("expression")).ToList();
        }

        private static PlaybackNoteScheduler.NoteEvent Note(int channel, int pitch, int velocity, long start, long end)
            => new(pitch, channel, velocity, start, end, null, AsModWheel);

        [Fact]
        public void TheLaneMovesTheWheel_BeforeTheFirstNote_AndAsItChanges_AndTheNotesDoNot()
        {
            // The wheel is 10 to tick 100 and 90 after it.
            var lane = new PlaybackNoteScheduler.ModWheelLane(0, 50, new[] { 10, 10, 90 });

            var outside = Play(new[] { lane }, Note(0, 60, 100, 0, 80), Note(0, 62, 100, 150, 220));

            Assert.Equal(new[] { "wheel 0 10", "on 0 60 v100", "off 0 60", "wheel 0 90", "on 0 62 v100", "off 0 62" }, outside);
        }

        [Fact]
        public void AVoiceWithNoLane_StillHasItsNotesMoveTheWheel()
        {
            var lane = new PlaybackNoteScheduler.ModWheelLane(0, 50, new[] { 10 });

            var outside = Play(new[] { lane }, Note(0, 60, 100, 0, 80), Note(1, 48, 70, 0, 80));

            Assert.Contains("wheel 0 10", outside);
            Assert.Contains("wheel 1 70", outside);
            Assert.DoesNotContain("wheel 0 100", outside);
        }

        [Fact]
        public void WhereTwoLanesGoOutOnOneChannel_TheFirstIsKept()
        {
            var first = new PlaybackNoteScheduler.ModWheelLane(0, 50, new[] { 20 });
            var second = new PlaybackNoteScheduler.ModWheelLane(0, 50, new[] { 30 });

            var outside = Play(new[] { first, second }, Note(0, 60, 100, 0, 80));

            Assert.Equal(new[] { "wheel 0 20", "on 0 60 v100", "off 0 60" }, outside);
        }

        // ── The exported file ──

        private static string[] ExportOneVoice(IReadOnlyList<MidiExporter.ExportControllerChange>? lane,
            params MidiExporter.ExportNote[] notes)
        {
            var layout = new MidiExporter.ExportLayout("", Array.Empty<MidiExporter.ExportMeter>(), Array.Empty<MidiExporter.ExportKey>(),
                new[] { new MidiExporter.ExportVoice(3, "Voice", Array.Empty<MidiExporter.ExportKey>())
                {
                    Aftertouch = AsModWheel,
                    ModWheelLane = lane
                } });
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-mod-wheel-lane-{Guid.NewGuid():n}.mid");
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
        public void AnExportedVoice_HoldsItsLaneAsTheModWheel_InPlaceOfItsNotesLevels()
        {
            var lane = new[]
            {
                new MidiExporter.ExportControllerChange(0, 10),
                new MidiExporter.ExportControllerChange(Q, 90),
                new MidiExporter.ExportControllerChange(5 * Q, 50) // after the last note: not written
            };
            var told = ExportOneVoice(lane, new MidiExporter.ExportNote(60, 80, 3, 0, Q), new MidiExporter.ExportNote(62, 64, 3, Q, Q));

            Assert.Equal(new[] { "0 controller 1 10", "0 on 60 v80", "480 off 60", "480 controller 1 90", "480 on 62 v64",
                "960 off 62" }.OrderBy(s => s), told.OrderBy(s => s));
            Assert.True(Array.IndexOf(told, "0 controller 1 10") < Array.IndexOf(told, "0 on 60 v80"));
            Assert.True(Array.IndexOf(told, "480 controller 1 90") < Array.IndexOf(told, "480 on 62 v64"));
        }

        [Fact]
        public void WithNoLane_TheNotesLevelsStillMoveTheWheel()
        {
            var told = ExportOneVoice(null, new MidiExporter.ExportNote(60, 80, 3, 0, Q));
            Assert.Contains("0 controller 1 80", told);
        }

        [Fact]
        public void TheLayoutOfAComposition_CarriesEachVoicesLane()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var surface = Surface(comp);
            comp.SetChannelModWheelCurve(surface[0], comp.NewModWheelCurve(77));

            var layout = MidiExporter.LayoutFrom(comp);

            var withLane = layout.Voices.Single(v => v.Channel == surface[0]);
            Assert.Equal(new[] { new MidiExporter.ExportControllerChange(0, 77) }, withLane.ModWheelLane);
            Assert.Null(layout.Voices.Single(v => v.Channel == surface[1]).ModWheelLane);
        }

        // ── The Channel Properties window ──

        [Fact]
        public void TheWindow_MakesTheLaneOnOk_AndAsksBeforeRemovingIt()
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
                int voice = Surface(comp)[0];
                var meta = comp.GetChannelMetadata(voice)!;

                var dlg = new ChannelPropertiesDialog(voice, meta, comp);
                try
                {
                    var check = (CheckBox)dlg.FindName("ModWheelLaneCheck");
                    Assert.True(check.IsEnabled);
                    Assert.False(check.IsChecked);
                    check.IsChecked = true;
                    Invoke(dlg, "Accept");
                }
                finally { dlg.Close(); }
                Assert.NotNull(meta.ModWheelCurve);
                Assert.All(meta.ModWheelCurve!.Anchors, a => Assert.Equal(Composition.NewModWheelLaneValue, ModWheelCurveSampler.ValueOf(a.Y)));
                var made = meta.ModWheelCurve;

                // Unchecked, and the question answered "keep it": the curve stays.
                var asked = new List<string>();
                dlg = new ChannelPropertiesDialog(voice, meta, comp) { ConfirmRemoval = m => { asked.Add(m); return false; } };
                try
                {
                    var check = (CheckBox)dlg.FindName("ModWheelLaneCheck");
                    Assert.True(check.IsChecked);
                    check.IsChecked = false;
                    Invoke(dlg, "Accept");
                }
                finally { dlg.Close(); }
                Assert.Single(asked);
                Assert.Same(made, meta.ModWheelCurve);

                // Answered "remove": it goes.
                dlg = new ChannelPropertiesDialog(voice, meta, comp) { ConfirmRemoval = _ => true };
                try
                {
                    ((CheckBox)dlg.FindName("ModWheelLaneCheck")).IsChecked = false;
                    Invoke(dlg, "Accept");
                }
                finally { dlg.Close(); }
                Assert.Null(meta.ModWheelCurve);

                // With no composition to span, no lane can be made.
                dlg = new ChannelPropertiesDialog(voice, meta);
                try { Assert.False(((CheckBox)dlg.FindName("ModWheelLaneCheck")).IsEnabled); }
                finally { dlg.Close(); }
            });
        }

        private static void Invoke(ChannelPropertiesDialog dlg, string method)
            => typeof(ChannelPropertiesDialog).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dlg, null);

        // ── The lane under the piano roll ──

        [Fact]
        public void TheLanes_ShowAModWheelLaneForTheVoice_WhileItHasACurve()
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
                var surface = Surface(comp);
                comp.GetChannelMetadata(surface[1])!.Name = "Altos";
                var host = new ChannelSetHost { Width = 900 };
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 700, ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, WindowStyle = WindowStyle.None,
                    Content = new ScrollViewer { Content = host }
                };
                window.Show();
                try
                {
                    host.Composition = comp;
                    Pump();
                    Assert.Empty(WheelLanes(host));

                    var curve = comp.NewModWheelCurve();
                    comp.SetChannelModWheelCurve(surface[1], curve);
                    Pump();
                    var lane = Assert.Single(WheelLanes(host));
                    Assert.Equal("Mod wheel \u2013 Altos", lane.HeaderText);
                    Assert.Same(curve, lane.Curve);
                    Assert.Equal(surface[1], lane.ChannelId);

                    comp.SetChannelModWheelCurve(surface[1], null);
                    Pump();
                    Assert.Empty(WheelLanes(host));
                }
                finally { window.Close(); }
            });
        }

        /// <summary>
        /// Pictures of the Channel Properties window with the lane checked and of the lanes with
        /// a drawn mod wheel lane, written to the folder named by MOD_WHEEL_LANE_PICTURES; with
        /// the variable unset, nothing is drawn.
        /// </summary>
        [Fact]
        public void Pictures_WhenAsked()
        {
            string? folder = Environment.GetEnvironmentVariable("MOD_WHEEL_LANE_PICTURES");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            TestApplication.RunOnApplicationThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
                var surface = Surface(comp);
                var meta = comp.GetChannelMetadata(surface[1])!;
                meta.Name = "Altos";
                var curve = comp.NewModWheelCurve(40);
                curve.InsertAnchor(StartPositionEx.Create(3, 1, 0, 1), 110 / 127.0);
                comp.SetChannelModWheelCurve(surface[1], curve);

                var dlg = new ChannelPropertiesDialog(surface[1], meta, comp)
                {
                    Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual
                };
                dlg.Show();
                try { Pump(); SavePicture((FrameworkElement)dlg.Content, Path.Combine(folder, "channel-properties.png")); }
                finally { dlg.Close(); }

                var host = new ChannelSetHost { Width = 900 };
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500, ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, WindowStyle = WindowStyle.None,
                    Content = host
                };
                window.Show();
                try
                {
                    host.Composition = comp;
                    Pump();
                    // The lane with its frame: the element of the lanes' stack that holds it.
                    var lane = WheelLanes(host).Single();
                    DependencyObject framed = lane;
                    while (LogicalTreeHelper.GetParent(framed) is { } parent && !ReferenceEquals(parent, host.PART_Stack))
                        framed = parent;
                    SavePicture((FrameworkElement)framed, Path.Combine(folder, "mod-wheel-lane.png"));
                }
                finally { window.Close(); }
            });
        }

        private static void SavePicture(FrameworkElement root, string path)
        {
            const double scale = 2;
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)Math.Ceiling(root.ActualWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale),
                96 * scale, 96 * scale, System.Windows.Media.PixelFormats.Pbgra32);
            var drawing = new System.Windows.Media.DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                var whole = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
                context.DrawRectangle(System.Windows.Media.Brushes.Black, null, whole);
                context.DrawRectangle(new System.Windows.Media.VisualBrush(root) { Stretch = System.Windows.Media.Stretch.None }, null, whole);
            }
            picture.Render(drawing);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            using var file = File.Create(path);
            encoder.Save(file);
        }

        private static List<FunctionChannelLane> WheelLanes(ChannelSetHost host)
            => Descendants(host.PART_Stack).OfType<FunctionChannelLane>().Where(l => l.ShowsMidiValue).ToList();

        private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var below in Descendants(child)) yield return below;
            }
        }

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
        }
    }
}
