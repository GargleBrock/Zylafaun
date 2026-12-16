using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// PROBE (his report 2026-11-29: an accidental changed in the piano roll reaches the
    /// Notation after a slight delay). Times the way from a change in place to the score
    /// drawn again: the settling wait, the score's build on the UI thread, the engine's
    /// layout and the painting of the systems in view. Runs only when NOTATION_LAG_PROBE
    /// names a .zycomp (or "test" for the 50-bar test composition); writes its figures to
    /// the file NOTATION_LAG_OUT names.
    /// </summary>
    public class NotationLagProbe
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
        }

        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        [Fact]
        public void TimeAnAccidentalFromTheRollToTheNotation()
        {
            string? piece = Environment.GetEnvironmentVariable("NOTATION_LAG_PROBE");
            if (string.IsNullOrEmpty(piece)) return;
            string outPath = Environment.GetEnvironmentVariable("NOTATION_LAG_OUT") ?? Path.Combine(Path.GetTempPath(), "notation-lag.txt");

            var report = new StringBuilder();
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    EnsureApplicationResources();
                    Composition comp = piece == "test"
                        ? Composition.CreateTestComposition()
                        : Zylafaun.Services.Serialization.CompositionFileService.Load(piece).Composition;
                    var vm = new PianoRollViewModel { Composition = comp };
                    var view = new NotationView();
                    var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                    void Layout() { view.Measure(new Size(1400, 900)); view.Arrange(new Rect(0, 0, 1400, 900)); view.UpdateLayout(); }
                    var genField = typeof(AlphaTabEngineHost).GetField("_generation", BindingFlags.NonPublic | BindingFlags.Instance)!;
                    int Gen() => (int)genField.GetValue(host)!;

                    int notes = comp.Measures.Sum(m => m.ChannelBars.Where(b => b != null).Sum(b => b!.Events.OfType<ZyNote>().Count()));
                    report.AppendLine($"Piece: {piece}");
                    report.AppendLine($"Bars {comp.Measures.Count}, staves {comp.GetSurfaceChannelsByScoreOrder().Count()}, notes {notes}");

                    var sw = Stopwatch.StartNew();
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    while ((host.Bounds == null || !view.IsDrawn) && sw.ElapsedMilliseconds < 120000) { Layout(); Pump(); Thread.Sleep(2); }
                    report.AppendLine($"First drawing: {sw.ElapsedMilliseconds} ms (systems {host.Bounds?.StaffSystems.Count})");

                    // The first note of the first staff that has one.
                    ZyNote? note = null;
                    foreach (var m in comp.Measures)
                    {
                        foreach (var ch in comp.GetSurfaceChannelsByScoreOrder())
                        {
                            note = m.GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).FirstOrDefault();
                            if (note != null) break;
                        }
                        if (note != null) break;
                    }
                    Assert.NotNull(note);
                    report.AppendLine($"Note changed: channel {note!.Channel}, bar {note.MeasureNumber}, key {note.MidiNoteNum}");
                    report.AppendLine("run  wait+build  layout+paint  total   (ms from the change; wait+build ends when the score is handed to the engine)");

                    var totals = new List<long>();
                    for (int run = 0; run < 6; run++)
                    {
                        var letters = StaffLetterMap.Resolve(comp, note.Channel, note.AbsoluteStartTime);
                        int genBefore = Gen();
                        var clock = Stopwatch.StartNew();
                        Assert.True(PitchLetterKeys.TrySetAccidental(note, run % 2 == 0 ? 1 : 0, letters));
                        NoteChannelLane.AnnouncePitchChanges(new[] { note }, comp.Measures);
                        long built = -1;
                        while (clock.ElapsedMilliseconds < 60000)
                        {
                            Layout();
                            Pump();
                            if (built < 0 && Gen() != genBefore) built = clock.ElapsedMilliseconds;
                            if (built >= 0 && view.IsDrawn) break;
                            Thread.Sleep(1);
                        }
                        long total = clock.ElapsedMilliseconds;
                        totals.Add(total);
                        report.AppendLine($"{run + 1,3}  {built,10}  {total - built,12}  {total,5}");
                        // Quiet between runs.
                        var quiet = Stopwatch.StartNew();
                        while (quiet.ElapsedMilliseconds < 400) { Pump(); Thread.Sleep(5); }
                    }

                    // The build alone, timed directly (same call as the view's whole-score build, without letters and clefs).
                    var channels = comp.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                    var measures = comp.Measures.ToList();
                    var buildTimes = new List<long>();
                    for (int i = 0; i < 4; i++)
                    {
                        var b = Stopwatch.StartNew();
                        CompositionToAlphaTab.Build(measures, channels, "x", null, new NotationBuildMap());
                        buildTimes.Add(b.ElapsedMilliseconds);
                    }
                    report.AppendLine($"Build alone (no letters/clefs callbacks): {string.Join(", ", buildTimes)} ms");
                    totals.Sort();
                    report.AppendLine($"Median total: {totals[totals.Count / 2]} ms");
                    view.Shutdown();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, report.ToString() + (error != null ? "\nERROR: " + error : ""));
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
