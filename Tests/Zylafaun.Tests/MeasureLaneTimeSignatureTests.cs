using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D594: the piano roll writes the time signature beside the measure number at measure 1 and
    /// wherever it changes. What begins where, and how the texts are placed.
    /// </summary>
    public class MeasureLaneTextTests
    {
        private static MeasureLaneEntry Entry(double x, string? number, string? signature = null) => new(x, number, signature);

        /// <summary>Six units a character, near enough to the lane's own letters.</summary>
        private static double Width(string text) => 6.0 * text.Length;

        private static string[] Texts(params MeasureLaneEntry[] entries) =>
            MeasureLaneText.Place(entries, Width).Select(l => l.Text).ToArray();

        private static void AssertNoneCovered(IReadOnlyList<MeasureLaneLabel> labels)
        {
            for (int i = 1; i < labels.Count; i++)
                if (labels[i].IsTimeSignature || labels[i - 1].IsTimeSignature)
                    Assert.True(labels[i].X >= labels[i - 1].X + Width(labels[i - 1].Text),
                        $"'{labels[i].Text}' at {labels[i].X} covers '{labels[i - 1].Text}' at {labels[i - 1].X}");
        }

        [Fact]
        public void BeginsAtTheFirstMeasureAndWhereTheNumbersChange()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 6);
            comp.ChangeMeter(3, 4, new ZyMeter(new TimeSignature(3, 4)));
            comp.ChangeMeter(6, 6, new ZyMeter(new TimeSignature(6, 8)));

            var begins = MeasureLaneText.Beginning(comp.Measures.ToList()).Select(s => s?.ToString()).ToArray();

            Assert.Equal(new[] { "4/4", null, "3/4", null, "4/4", "6/8" }, begins);
        }

        [Fact]
        public void WideMeasures_EveryNumberStands_TheTimeSignatureRightOfItsOwn()
        {
            var labels = MeasureLaneText.Place(new[]
            {
                Entry(0, "1", "4/4"), Entry(300, "2"), Entry(600, "3", "3/4"), Entry(825, "4")
            }, Width);

            Assert.Equal(new[] { "1", "4/4", "2", "3", "3/4", "4" }, labels.Select(l => l.Text));
            Assert.Equal(new[] { false, true, false, false, true, false }, labels.Select(l => l.IsTimeSignature));
            Assert.Equal(603, labels[3].X);
            Assert.Equal(603 + 6 + MeasureLaneText.BetweenTexts, labels[4].X);
            AssertNoneCovered(labels);
        }

        [Fact]
        public void NarrowMeasures_TheTimeSignatureStands_AndTheNumbersItWouldCoverAreLeftOut()
        {
            // Measures 12 wide: "7 3/4" takes 28 and needs the room of 8 and 9.
            var entries = Enumerable.Range(1, 12).Select(n => Entry((n - 1) * 12.0, n.ToString(), n == 7 ? "3/4" : null)).ToArray();
            var labels = MeasureLaneText.Place(entries, Width);

            Assert.Contains("7", labels.Select(l => l.Text));
            Assert.Contains("3/4", labels.Select(l => l.Text));
            Assert.DoesNotContain("8", labels.Select(l => l.Text));
            Assert.DoesNotContain("9", labels.Select(l => l.Text));
            Assert.Contains("10", labels.Select(l => l.Text));
            AssertNoneCovered(labels);
        }

        [Fact]
        public void AMeasureWithoutANumber_StillSaysItsTimeSignature()
        {
            // As on the map: numbers at 1 and every tenth, the change at measure 7.
            Assert.Equal(new[] { "1", "4/4", "3/4", "10" },
                Texts(Entry(0, "1", "4/4"), Entry(120, null, "3/4"), Entry(180, "10")));
        }

        [Fact]
        public void AnEarlierNumberThatReachesATimeSignatureGivesWay()
        {
            Assert.Equal(new[] { "3/4" }, Texts(Entry(0, "10"), Entry(5, null, "3/4")));
        }

        [Fact]
        public void TwoTimeSignaturesWithNoRoomForBoth_TheLaterIsLeftOut()
        {
            Assert.Equal(new[] { "5/4", "8" },
                Texts(Entry(0, null, "5/4"), Entry(10, "2", "4/4"), Entry(60, "8")));
        }
    }

    /// <summary>
    /// D594 in a real piano roll in an off-screen window, through a re-bar, its undo and its redo.
    /// Run alone, as <see cref="PianoRollKeyboardAlignmentTests"/> is: the undo history is the program's one.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class MeasureLaneTimeSignatureTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void Pump(int ms)
        {
            var until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(10);
            }
        }

        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12);
            foreach (var m in comp.Measures.ToList())
                for (int b = 0; b < 4; b++)
                    m.GetChannelBar(1)!.AddEvent(new ZyNote((ulong)b * Q, Q, 60 + b, channel: 1), comp);
            return comp;
        }

        /// <summary>The texts of the measure-number lane from left to right, a time signature in square brackets.</summary>
        private static string LaneReads(PianoRollView view)
        {
            var lane = (Canvas)view.FindName("TopLaneCanvas");
            return string.Join(" ", lane.Children.OfType<TextBlock>()
                .OrderBy(Canvas.GetLeft)
                .Select(t => ReferenceEquals(t.Foreground, SketchView.SignatureTextBrush) ? $"[{t.Text}]" : t.Text));
        }

        [Fact]
        public void TheLaneSaysTheTimeSignature_AtMeasureOneAndWhereItChanges_ThroughUndoAndRedo()
        {
            RunOnStaThread(() =>
            {
                var view = new PianoRollView();
                var window = new Window
                {
                    Width = 1400, Height = 800, Left = -20000, Top = -20000,
                    ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, Content = view
                };
                window.Show();
                try
                {
                    Pump(500);
                    var comp = Piece();
                    var vm = (PianoRollViewModel)view.DataContext;
                    view.EnsureDefaultTempoCurve(comp);
                    vm.Composition = comp;
                    view.LoadComposition(comp);
                    Pump(800);
                    Assert.Equal("1 [4/4] 2 3 4 5 6 7 8 9 10 11 12", LaneReads(view));

                    void Redraw() => view.LoadComposition(comp);
                    var made = MeterRewrite.Apply(comp,
                        new MeterRewriteRequest(7, 12, new ZyMeter(new TimeSignature(3, 4)), MeterRewriteMode.Rebar), Redraw);
                    Assert.True(made.Changed);
                    Redraw();
                    Pump(300);
                    Assert.Equal("1 [4/4] 2 3 4 5 6 7 [3/4] 8 9 10 11 12 13 14", LaneReads(view));

                    UndoRedoManager.Instance.Undo();
                    Pump(300);
                    Assert.Equal("1 [4/4] 2 3 4 5 6 7 8 9 10 11 12", LaneReads(view));

                    UndoRedoManager.Instance.Redo();
                    Pump(300);
                    Assert.Equal("1 [4/4] 2 3 4 5 6 7 [3/4] 8 9 10 11 12 13 14", LaneReads(view));
                }
                finally { window.Close(); }
            });
        }
    }
}
