using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Notation tab on the engine host (D395), built from its real XAML on an STA
    /// thread with the app's resource dictionaries: a composition loads and engraves
    /// through the host, the readout names it, and a selection made in the piano-roll
    /// view-model marks the notehead on the overlay.
    ///
    /// <para>D562: run alone, beside no other test — its drags make edits on the program's one
    /// undo history, on which tests of other classes press undo.</para>
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationViewEngineHostTests
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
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

        private static (byte b, byte g, byte r, byte a) PixelAt(AlphaTabEngineHost host, double x, double y)
        {
            int w = (int)Math.Ceiling(host.ActualWidth), h = (int)Math.Ceiling(host.ActualHeight);
            if (w <= 0 || h <= 0) return (0, 0, 0, 0);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(host);
            var buf = new byte[4];
            rtb.CopyPixels(new Int32Rect(Math.Clamp((int)Math.Round(x), 0, w - 1), Math.Clamp((int)Math.Round(y), 0, h - 1), 1, 1), buf, 4, 0);
            return (buf[0], buf[1], buf[2], buf[3]);
        }

        private static bool PumpUntil(Func<bool> done, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (!done() && sw.ElapsedMilliseconds < timeoutMs)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
            return done();
        }

        [Fact]
        public void NotationView_EngravesTheComposition_AndMarksTheSelectedNote()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;

                var view = new NotationView();
                view.Measure(new Size(900, 600));
                view.Arrange(new Rect(0, 0, 900, 600));
                view.LoadFromPianoRoll(vm);

                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var status = (TextBlock)view.FindName("StatusReadout");

                // The engine thread lays out; the dispatcher must run for the result to land.
                Assert.True(PumpUntil(() =>
                {
                    view.Measure(new Size(900, 600));
                    view.Arrange(new Rect(0, 0, 900, 600));
                    return host.Bounds != null;
                }, 20000), "the composition should be laid out through the host");
                Assert.StartsWith("Notation — Composition", status.Text);
                Assert.Equal(50, host.Bounds!.StaffSystems.Sum(s => s.Bars.Count));
                Assert.True(host.ContentHeight > 600, "fifty bars of two voices stand taller than the viewport");

                // A note selected in the roll's view-model is ENGRAVED in the selection color
                // (#FF4242 since the D559 first amendment): its notehead pixel on the host
                // takes that color (D395 first amendment), with no new layout.
                var first = composition.Measures[0];
                ZyNote? note = null;
                foreach (var ch in composition.GetSurfaceChannelsByScoreOrder())
                {
                    note = first.GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>().FirstOrDefault();
                    if (note != null) break;
                }
                Assert.NotNull(note);
                var headBounds = host.Bounds.StaffSystems[0].Bars[0].Bars
                    .SelectMany(staffBar => staffBar.Beats)
                    .SelectMany(beat => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)beat.Notes
                                        ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                    .First(nb => (int)nb.Note.RealValue == note!.MidiNoteNum)
                    .NoteHeadBounds;
                double cx = headBounds.X + headBounds.W / 2, cy = headBounds.Y + headBounds.H / 2;
                Assert.True(PumpUntil(() => PixelAt(host, cx, cy).a > 200, 15000), "the first system should be painted");
                var before = PixelAt(host, cx, cy);
                Assert.True(before.g < 80, $"the notehead should be dark before selection, was g{before.g}");

                vm.SelectedNote = note;
                Assert.True(PumpUntil(() => IsColor(PixelAt(host, cx, cy), SelectionColor), 10000),
                            "the selected notehead should be engraved in the Notation's selection color");

                view.Shutdown();
            });
        }

        // The color the Notation engraves the selected note and rest in (D559 and its amendments).
        private static readonly (byte R, byte G, byte B) SelectionColor =
            (NotationView.NoteSelectionColor.R, NotationView.NoteSelectionColor.G, NotationView.NoteSelectionColor.B);

        private static bool IsColor((byte b, byte g, byte r, byte a) pixel, (byte R, byte G, byte B) color, int within = 14)
            => pixel.a > 200 && Math.Abs(pixel.r - color.R) <= within && Math.Abs(pixel.g - color.G) <= within
               && Math.Abs(pixel.b - color.B) <= within;

        [Fact]
        public void NotationView_D559_TheSelectedNoteTakesTheSelectionColor_OnBothGrounds_AndKeepsItWhenLaidOutAgain()
        {
            // D559 first amendment, his words 2026-12-01, after the cursor's magenta had been
            // tried for an evening: "The magenta doesn't stand out quite well enough. Try this
            // for the highlight color in the notation window. #FF4242"
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var ground = (Border)view.FindName("NotationGround");
                var cursorLine = (System.Windows.Shapes.Rectangle)view.FindName("CursorLine");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); }

                // Two notes of one of the first bars, each the only note on its key in that bar,
                // so each is found again by its key in whatever layout stands.
                int bar = -1;
                ZyNote? earlier = null, later = null;
                for (int m = 0; m < 6 && later == null; m++)
                {
                    var alone = composition.GetSurfaceChannelsByScoreOrder()
                        .SelectMany(ch => composition.Measures[m].GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>() ?? Enumerable.Empty<ZyNote>())
                        .GroupBy(n => n.MidiNoteNum).Where(g => g.Count() == 1).Select(g => g.Single()).ToList();
                    if (alone.Count < 2) continue;
                    bar = m;
                    earlier = alone[0];
                    later = alone[1];
                }
                Assert.NotNull(later);

                // The first is selected when the score is built: its color is engraved at the build.
                vm.SelectedNote = earlier;
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                            "the composition should be laid out through the host");

                (byte b, byte g, byte r, byte a) Head(ZyNote note)
                {
                    var bounds = host.Bounds;
                    if (bounds == null) return (0, 0, 0, 0);
                    var head = bounds.StaffSystems.SelectMany(s => s.Bars).First(b => (int)b.Index == bar).Bars
                        .SelectMany(staffBar => staffBar.Beats)
                        .SelectMany(beat => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)beat.Notes
                                            ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                        .First(nb => (int)nb.Note.RealValue == note.MidiNoteNum)
                        .NoteHeadBounds;
                    return PixelAt(host, head.X + head.W / 2, head.Y + head.H / 2);
                }
                bool IsSelected(ZyNote note) { Layout(); return IsColor(Head(note), SelectionColor); }
                // Neither black notes nor the black ground's gray notes have a color: red, green and blue alike.
                bool IsUncolored(ZyNote note)
                {
                    Layout();
                    var p = Head(note);
                    return p.a > 200 && Math.Abs(p.r - p.g) < 30 && Math.Abs(p.b - p.g) < 30;
                }
                bool GroundIsBlack() => ((System.Windows.Media.SolidColorBrush)ground.Background).Color.G < 40;

                // The color he ordered; the cursor line keeps its magenta.
                Assert.Equal(System.Windows.Media.Color.FromRgb(0xFF, 0x42, 0x42), NotationView.NoteSelectionColor);
                Assert.Equal(System.Windows.Media.Color.FromRgb(0xFF, 0x00, 0xFF),
                             ((System.Windows.Media.SolidColorBrush)cursorLine.Fill).Color);

                Assert.True(PumpUntil(() => IsSelected(earlier!), 15000), $"the note selected at the build should be in the selection color, was {Head(earlier!)}");
                Assert.False(GroundIsBlack());

                // The selection moves to another note with no build, as a click does.
                vm.SelectedNote = later;
                Assert.True(PumpUntil(() => IsSelected(later!) && IsUncolored(earlier!), 15000),
                            $"the selection color should move to the note selected last: it was {Head(later!)}, the earlier {Head(earlier!)}");

                // The black ground: the same score laid out again. The same note, the same color.
                var invert = (Button)view.FindName("InvertButton");
                invert.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(PumpUntil(() => { Layout(); return view.IsDrawn && GroundIsBlack() && Head(later!).a > 200 && Head(earlier!).a > 200; }, 20000),
                            "the black ground should be drawn");
                Assert.True(PumpUntil(() => IsSelected(later!), 5000), $"on the black ground the selected notehead should be in the selection color, was {Head(later!)}");
                Assert.True(IsUncolored(earlier!), $"on the black ground the note selected earlier should have no color, was {Head(earlier!)}");

                // And the white ground again.
                invert.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(PumpUntil(() => { Layout(); return view.IsDrawn && !GroundIsBlack() && Head(later!).a > 200 && Head(earlier!).a > 200; }, 20000),
                            "the white ground should be drawn again");
                Assert.True(PumpUntil(() => IsSelected(later!), 5000), $"on the white ground again the selected notehead should be in the selection color, was {Head(later!)}");
                Assert.True(IsUncolored(earlier!), $"on the white ground again the note selected earlier should have no color, was {Head(earlier!)}");

                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_D561_ShowsAGroup_AddsByShiftClick_SelectsByBox_ClearsOnEmptySpace_AndDragsTheGroup()
        {
            // His order 2026-12-01: "Group selection has not been implemented in the notation
            // window yet. Do that."
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); }
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                            "the composition should be laid out through the host");

                // Two notes of the second bar, each alone on its key there, one on each staff
                // when the bar has notes on both.
                const int bar = 1;
                var inBar = composition.GetSurfaceChannelsByScoreOrder()
                    .SelectMany(ch => composition.Measures[bar].GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>() ?? Enumerable.Empty<ZyNote>())
                    .GroupBy(n => (n.Channel, n.MidiNoteNum)).Where(g => g.Count() == 1).Select(g => g.Single())
                    .OrderBy(n => n.Channel).ThenBy(n => n.StartTime).ToList();
                Assert.True(inBar.Count >= 2, "the test wants two notes in the second bar");
                var a = inBar.First();
                var b = inBar.First(n => n.Channel != a.Channel || n.StartTime != a.StartTime);

                // Null while a new layout is on its way (the identity map is the new score's, the
                // bounds still the old one's).
                AlphaTab.Rendering.Utils.NoteBounds? HeadOf(ZyNote n)
                    => host.Bounds?.StaffSystems.SelectMany(s => s.Bars).FirstOrDefault(mb => (int)mb.Index == bar)?.Bars
                        .SelectMany(staffBar => staffBar.Beats)
                        .SelectMany(beat => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)beat.Notes
                                            ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                        .FirstOrDefault(nb => (int)nb.Note.RealValue == n.MidiNoteNum && ReferenceEquals(NotationSourceOf(view, nb.Note), n));
                Point Center(ZyNote n) { var h = HeadOf(n)!.NoteHeadBounds; return new Point(h.X + h.W / 2, h.Y + h.H / 2); }
                // Every pixel of the head's box: a half or whole note's head is a ring, and a staff
                // or ledger line may run through its middle, so no one pixel can be relied on.
                List<(byte b, byte g, byte r, byte a)> HeadPixels(ZyNote n)
                {
                    if (HeadOf(n) is not { } head) return new List<(byte, byte, byte, byte)>();
                    var h = head.NoteHeadBounds;
                    int w = (int)Math.Ceiling(host.ActualWidth), ht = (int)Math.Ceiling(host.ActualHeight);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, ht, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(host);
                    int x0 = Math.Clamp((int)Math.Floor(h.X), 0, w - 1), y0 = Math.Clamp((int)Math.Floor(h.Y), 0, ht - 1);
                    int x1 = Math.Clamp((int)Math.Ceiling(h.X + h.W), x0 + 1, w), y1 = Math.Clamp((int)Math.Ceiling(h.Y + h.H), y0 + 1, ht);
                    var buf = new byte[(x1 - x0) * (y1 - y0) * 4];
                    rtb.CopyPixels(new Int32Rect(x0, y0, x1 - x0, y1 - y0), buf, (x1 - x0) * 4, 0);
                    var px = new List<(byte, byte, byte, byte)>();
                    for (int i = 0; i < buf.Length; i += 4) px.Add((buf[i], buf[i + 1], buf[i + 2], buf[i + 3]));
                    return px;
                }
                bool IsRed(ZyNote n) { Layout(); return HeadPixels(n).Count(p => IsColor(p, SelectionColor)) >= 4; }
                bool IsPlain(ZyNote n) { Layout(); var px = HeadPixels(n); return !px.Any(p => IsColor(p, SelectionColor, 30)) && px.Any(p => p.a > 200 && p.g < 80 && p.r < 80); }

                // 1. A group selected elsewhere (the roll's box, here the view-model) is drawn whole.
                vm.SelectEvents(new ChannelEvent[] { a, b }, additive: false);
                Assert.Equal(2, vm.SelectedEvents.Count);
                Assert.True(PumpUntil(() => IsRed(a) && IsRed(b), 15000), "both notes of the group should be red");

                // 2. A plain click on one selects it alone; Shift+click on the other adds it.
                Assert.True(view.BeginPressAt(Center(b), shift: false));
                view.EndPitchDrag(released: true);
                Assert.True(PumpUntil(() => IsRed(b) && IsRed(a), 2000), "a press on a note of the group keeps the group until the release");
                Assert.True(PumpUntil(() => IsRed(b) && IsPlain(a), 15000), "released without a drag, the note is selected alone");
                Assert.True(view.BeginPressAt(Center(a), shift: true));
                Assert.True(PumpUntil(() => IsRed(a) && IsRed(b), 15000), "Shift+click should add the note to the selection");
                Assert.Equal(2, vm.SelectedEvents.Count);

                // 3. A click on empty space clears the selection (the page's top-left corner,
                //    far from every notehead and outside every staff).
                Assert.True(view.BeginPressAt(new Point(1, 1), shift: false));
                view.EndSelectionPress();
                Assert.True(PumpUntil(() => IsPlain(a) && IsPlain(b), 15000), "a click on empty space should clear the selection");
                Assert.Empty(vm.SelectedEvents);

                // 4. A box drawn from there over the whole bar selects every note in it.
                var barBounds = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).First(mb => (int)mb.Index == bar).VisualBounds;
                var expected = view.EventsInBox(new Rect(barBounds.X, barBounds.Y, barBounds.W, barBounds.H));
                Assert.Contains(a, expected);
                Assert.Contains(b, expected);
                Assert.True(view.BeginPressAt(new Point(1, 1), shift: false));
                view.MoveSelectionPressTo(new Point(barBounds.X + barBounds.W - 1, barBounds.Y + barBounds.H));
                view.EndSelectionPress();
                Assert.True(PumpUntil(() => IsRed(a) && IsRed(b), 15000), "the box should select the notes it touches");
                Assert.True(vm.SelectedEvents.Count >= expected.Count);

                // 5. A press on a note of the group, dragged up a staff position, moves the
                //    group: every note one letter up in its own key; one undo puts them back.
                vm.SelectEvents(new ChannelEvent[] { a, b }, additive: false);
                Assert.True(PumpUntil(() => IsRed(a) && IsRed(b), 15000));
                int aBefore = a.MidiNoteNum, bBefore = b.MidiNoteNum;
                int aExpected = Zylafaun.Services.Editing.StaffLetterMap.Resolve(composition, a.Channel, a.AbsoluteStartTime).Step(aBefore, a.Accidental, 1);
                int bExpected = Zylafaun.Services.Editing.StaffLetterMap.Resolve(composition, b.Channel, b.AbsoluteStartTime).Step(bBefore, b.Accidental, 1);
                var staffBar = HeadOf(a).BeatBounds.BarBounds;
                double step = staffBar.VisualBounds.H / 8.0;
                var press = Center(a);
                Assert.True(view.BeginPressAt(press, shift: false));
                view.MovePitchDragTo(press.Y - 1.2 * step);
                Assert.Equal(aExpected, a.MidiNoteNum);
                Assert.Equal(bExpected, b.MidiNoteNum);
                view.EndPitchDrag(released: true);
                Assert.Equal(2, vm.SelectedEvents.Count);
                Assert.True(a.AlteredByUser && b.AlteredByUser);

                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                int Pitch(ZyNote n) => composition.Measures[bar].GetChannelBar(n.Channel)!.Events.OfType<ZyNote>()
                    .First(x => x.StartTime == n.StartTime).MidiNoteNum;
                Assert.Equal(aBefore, Pitch(a));
                Assert.Equal(bBefore, Pitch(b));

                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_D562_ReadsANoteFromThePointer_FindsTheBarAboveTheStaff_AndRefusesACarryOutsideTheScore()
        {
            // His order 2026-12-01 (the survey's 8b, 13b, 6b): Ctrl+click makes a note at the line
            // or space and the time under the pointer; above a bar's top staff the bar's number
            // stands; a selection carried past the score's last staff is refused.
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); }
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                            "the composition should be laid out through the host");

                const int bar = 1;
                var masterBar = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).First(mb => (int)mb.Index == bar);
                int division = vm.SnapToGridDivision > 0 ? vm.SnapToGridDivision : 16;
                ulong grid = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)division;

                // 1. The pointer on a notehead reads back that note's voice, its line or space (its
                // pitch, or a semitone from it where the note carries its own sharp or flat), and
                // its start on the roll's grid.
                var heads = masterBar.Bars.SelectMany(sb => sb.Beats)
                    .SelectMany(b => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)b.Notes
                                     ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                    .Select(nb => (nb, src: NotationSourceOf(view, nb.Note)))
                    .Where(x => x.src != null && x.src.OwningBar != null)
                    .ToList();
                Assert.NotEmpty(heads);
                foreach (var (nb, src) in heads)
                {
                    var h = nb.NoteHeadBounds;
                    var center = new Point(h.X + h.W / 2, h.Y + h.H / 2);
                    bool found = view.TryNoteAt(center, out int channel, out ulong chronon, out int midi);
                    string Describe()
                    {
                        if (!view.TryStaffAt(center, null, out var sb, out int st, out var mbb)) return "no staff";
                        var v = sb.VisualBounds; var r = sb.RealBounds;
                        return $"head y {center.Y:F1}; staff {st} visual {v.Y:F1}+{v.H:F1}, real {r.Y:F1}+{r.H:F1}; bar {(int)mbb.Index}";
                    }
                    Assert.True(found, "a staff under a notehead: " + Describe());
                    Assert.Equal(src!.Channel, channel);
                    Assert.InRange(midi - src.MidiNoteNum, -1, 1);
                    Assert.Equal((src.AbsoluteStartTime + grid / 2) / grid * grid, chronon);
                }

                // 2. Two spaces above the bar's top staff, in the middle of the bar: that bar.
                var top = masterBar.Bars.First(b => b?.Bar != null).VisualBounds;
                var above = new Point(masterBar.VisualBounds.X + masterBar.VisualBounds.W / 2, top.Y - top.H / 2);
                Assert.Same(composition.Measures[bar], view.BarAboveStaffAt(above));
                // On the staff itself, none.
                Assert.Null(view.BarAboveStaffAt(new Point(above.X, top.Y + top.H / 2)));

                // 3. A note of the last staff carried one staff further down: refused, nothing changed.
                var channels = composition.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                var last = composition.Measures[bar].GetChannelBar(channels[^1])!.Events.OfType<ZyNote>().First();
                vm.SelectEvents(new ChannelEvent[] { last }, additive: false);
                Assert.False(view.CarrySelectionToStaff(1, copy: false));
                Assert.Equal(channels[^1], last.Channel);
                Assert.Contains(last, composition.Measures[bar].GetChannelBar(channels[^1])!.Events);

                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_D562FirstAmendment_DragsOneNoteOfAChord_AndRefusesADropOnAnotherNoteOfIt()
        {
            // His "yes, build 7b and 9b as you describe them here" (2026-12-01): one note of a
            // chord, selected by itself, is dragged up or down by lines and spaces, the chord's
            // other notes staying; a drop on a pitch the chord already holds is refused.
            RunOnStaThread(() =>
            {
                const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
                var channels = composition.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                for (int v = 0; v < channels.Count; v++)
                    for (int m = 0; m < 4; m++)
                    {
                        var bar = composition.Measures[m].GetChannelBar(channels[v])!;
                        for (int b = 0; b < 4; b++)
                            if (!(m == 1 && v == 0 && b == 0))
                                bar.AddEvent(new ZyNote((ulong)b * Q, Q, 67 - 12 * v + (b % 2) * 2, channel: channels[v]), composition);
                    }
                // C5 and E5 together on the first beat of the second bar of the upper voice.
                var chord = new ZyChord { StartTime = 0, AbsoluteStartTime = composition.Measures[1].StartTime, MetricChronons = Q, Channel = channels[0] };
                chord.AddNote(new ZyNote { MidiNoteNum = 72, Velocity = 80 });
                chord.AddNote(new ZyNote { MidiNoteNum = 76, Velocity = 80 });
                composition.Measures[1].GetChannelBar(channels[0])!.AddEvent(chord, composition);
                var low = chord.Notes.Single(n => n.MidiNoteNum == 72);
                var high = chord.Notes.Single(n => n.MidiNoteNum == 76);

                var vm = new PianoRollViewModel();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); }
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                            "the composition should be laid out through the host");

                var mapField = typeof(NotationView).GetField("_map", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                AlphaTab.Rendering.Utils.NoteBounds? HeadOf(int midi)
                {
                    var map = (Zylafaun.Services.Notation.NotationBuildMap?)mapField.GetValue(view);
                    return map == null ? null : host.Bounds?.StaffSystems.SelectMany(s => s.Bars).SelectMany(mb => mb.Bars)
                        .SelectMany(sb => sb.Beats)
                        .SelectMany(beat => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)beat.Notes
                                            ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                        .FirstOrDefault(nb => ReferenceEquals(map.SelectableEventOf(nb.Note), chord) && NotationSourceOf(view, nb.Note)?.MidiNoteNum == midi);
                }
                Point Center(AlphaTab.Rendering.Utils.NoteBounds nb) => new(nb.NoteHeadBounds.X + nb.NoteHeadBounds.W / 2, nb.NoteHeadBounds.Y + nb.NoteHeadBounds.H / 2);
                int Marked() => ((System.Collections.ICollection)typeof(NotationView)
                    .GetField("_markedNotes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!).Count;

                // 1. The one note selected by itself (as the roll's double-click selects it): its head alone is marked.
                vm.SelectedChordTone = (chord, high);
                Assert.True(PumpUntil(() => Marked() == 1, 10000), "one head marked");

                // 2. Pressed and dragged up two staff positions: E5 → G5; C5 stays.
                var head = HeadOf(76);
                Assert.NotNull(head);
                double step = head!.BeatBounds.BarBounds.VisualBounds.H / 8.0;
                var at = Center(head);
                Assert.True(view.BeginSelectedToneDragAt(at));
                view.MoveToneDragTo(at.Y - 2 * step);
                Assert.Equal(79, high.MidiNoteNum);
                Assert.Equal(72, low.MidiNoteNum);
                view.EndToneDrag();
                Assert.Equal(79, high.MidiNoteNum);
                Assert.True(high.AlteredByUser);

                // 3. Dragged down four positions onto C5, which the chord holds: it goes back to G5.
                Assert.True(PumpUntil(() => { Layout(); return HeadOf(79) != null && view.IsDrawn; }, 15000), "G5 drawn");
                var again = Center(HeadOf(79)!);
                Assert.True(view.BeginSelectedToneDragAt(again));
                view.MoveToneDragTo(again.Y + 4 * step);
                Assert.Equal(72, high.MidiNoteNum);
                view.EndToneDrag();
                Assert.Equal(79, high.MidiNoteNum);
                Assert.Contains("already holds", vm.StatusText);

                view.Shutdown();
            });
        }

        // The note a drawn notehead was built from, through the view's identity map.
        private static ZyNote? NotationSourceOf(NotationView view, AlphaTab.Model.Note drawn)
        {
            var field = typeof(NotationView).GetField("_map", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var map = (Zylafaun.Services.Notation.NotationBuildMap?)field?.GetValue(view);
            return map != null && map.SourceOf.TryGetValue(drawn, out var n) ? n : null;
        }

        [Fact]
        public void NotationView_CursorIsAOnePixelMagentaLine_WhoseGrabDragsItAcrossBarsAndSystems()
        {
            // D419 third amendment (his order 2026-11-25): a one-pixel magenta line with the
            // piano roll's triangular grab on its top end; the grab moves the cursor from here.
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                vm.Composition = Composition.CreateTestComposition();

                var view = new NotationView();
                view.Measure(new Size(900, 600));
                view.Arrange(new Rect(0, 0, 900, 600));
                view.LoadFromPianoRoll(vm);
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var line = (System.Windows.Shapes.Rectangle)view.FindName("CursorLine");
                var grab = (System.Windows.Shapes.Polygon)view.FindName("CursorGrab");

                Assert.True(PumpUntil(() =>
                {
                    view.Measure(new Size(900, 600));
                    view.Arrange(new Rect(0, 0, 900, 600));
                    return host.Bounds != null && line.Visibility == Visibility.Visible;
                }, 20000), "the score should be laid out with the line at the roll's cursor");

                Assert.Equal(1.0, line.Width);
                Assert.Equal(System.Windows.Media.Color.FromRgb(0xFF, 0x00, 0xFF),
                             ((System.Windows.Media.SolidColorBrush)line.Fill).Color);
                Assert.False(line.IsHitTestVisible);
                Assert.Equal(Visibility.Visible, grab.Visibility);

                double LineX() => Canvas.GetLeft(line) + line.Width / 2;
                // The grab's point (6, 8 in its own drawing) stands on the line's top end.
                void AssertGrabOnLine()
                {
                    Assert.Equal(LineX(), Canvas.GetLeft(grab) + 6, 3);
                    Assert.Equal(Canvas.GetTop(line), Canvas.GetTop(grab) + 8, 3);
                }
                AssertGrabOnLine();

                // Into the middle of the first system's third bar: the line stands where the hand is.
                var systems = host.Bounds!.StaffSystems;
                Assert.True(systems.Count >= 2, "fifty bars should fill more than one system");
                var bar3 = systems[0].Bars[2].VisualBounds;
                var to = new Point(bar3.X + bar3.W / 2, bar3.Y + bar3.H / 2);
                Assert.True(view.BeginCursorDrag());
                view.MoveCursorDragTo(to);
                Assert.InRange(LineX(), to.X - 0.5, to.X + 0.5);
                Assert.Equal(bar3.Y, Canvas.GetTop(line), 3);
                AssertGrabOnLine();

                // Down onto the second system: the line follows to that line of the score.
                var sys2bar = systems[1].Bars[1].VisualBounds;
                var down = new Point(sys2bar.X + sys2bar.W / 2, sys2bar.Y + sys2bar.H / 2);
                view.MoveCursorDragTo(down);
                Assert.InRange(LineX(), down.X - 0.5, down.X + 0.5);
                Assert.Equal(sys2bar.Y, Canvas.GetTop(line), 3);
                AssertGrabOnLine();

                // Released (no main window here to move the roll's cursor): the line stays.
                view.EndCursorDrag();
                Assert.InRange(LineX(), down.X - 0.5, down.X + 0.5);
                Assert.Equal(Visibility.Visible, grab.Visibility);

                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_ControlLaneFoldsOntoRows_AndNoControlPassesItsEdge()
        {
            // D415 eighth amendment (his words 2026-11-26: "The Control lanes could fold to
            // fit"). The view's widths in the Notation window at 320 (its least), 480 and 900:
            // the window's frame and border take 14. D564 added the Advance group: one row more
            // at the two narrower widths (the readout no longer fits beside the last group).
            RunOnStaThread(() =>
            {
                var view = new NotationView();
                var lane = (FoldingLanePanel)view.FindName("ControlLane");
                foreach (var (width, rows) in new[] { (306.0, 4), (466.0, 3), (886.0, 1) })
                {
                    view.Measure(new Size(width, 600));
                    view.Arrange(new Rect(0, 0, width, 600));
                    Assert.Equal(rows, lane.RowCount);
                    foreach (UIElement group in lane.Children)
                    {
                        var r = group.TransformToAncestor(lane).TransformBounds(new Rect(group.RenderSize));
                        Assert.True(r.Right <= lane.ActualWidth + 0.5, $"at {width} a group ends at {r.Right}, past the lane's {lane.ActualWidth}");
                        Assert.True(r.Left >= -0.5);
                    }
                }
                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_KeepsItsPlace_WhenTheScoreReFoldsToANewWidth()
        {
            // D415 eighth amendment: a long piece scrolled to its middle, made narrower and then
            // wider again: the line of the score holding the bar that stood at the top of the view
            // stands where it stood.
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                vm.Composition = Composition.CreateTestComposition();
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var scroll = (ScrollViewer)view.FindName("NotationScroll");
                double width = 900;
                void Layout()
                {
                    view.Measure(new Size(width, 600));
                    view.Arrange(new Rect(0, 0, width, 600));
                    view.UpdateLayout();
                }
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && !host.IsResizePending; }, 20000),
                            "the score should be laid out");

                double middle = host.ContentHeight / 2;
                scroll.ScrollToVerticalOffset(middle);
                Assert.True(PumpUntil(() => { Layout(); return Math.Abs(scroll.VerticalOffset - middle) < 1; }, 5000),
                            "the score should scroll to its middle");
                var anchor = view.FindReflowAnchor();
                Assert.NotNull(anchor);

                double SystemTopFromViewTop(int bar)
                {
                    foreach (var s in host.Bounds!.StaffSystems)
                        if (s.Bars.Any(b => (int)b.Index == bar))
                            return s.VisualBounds.Y - (scroll.VerticalOffset - 12);
                    throw new Xunit.Sdk.XunitException($"bar {bar} is not in the score");
                }

                foreach (double newWidth in new[] { 560.0, 900.0 })
                {
                    int systemsBefore = host.Bounds!.StaffSystems.Count;
                    width = newWidth;
                    Assert.True(PumpUntil(() =>
                    {
                        Layout();
                        return !host.IsResizePending && host.Bounds!.StaffSystems.Count != systemsBefore
                               && Math.Abs(SystemTopFromViewTop(anchor!.Value.Bar) - anchor.Value.FromViewTop) < 2;
                    }, 20000), $"at {newWidth} the bar {anchor!.Value.Bar} should stand {anchor.Value.FromViewTop:0.#} below the view's top, "
                               + $"stood {SystemTopFromViewTop(anchor.Value.Bar):0.#}");
                }
                view.Shutdown();
            });
        }

        /// <summary>A keypad standing in for the piano roll's.</summary>
        private sealed class StandInKeypad : IKeypadHost
        {
            public bool Open;
            public KeypadKey? Pressed;
            public bool IsKeypadAvailable => true;
            public bool IsKeypadOpen => Open;
            public void OpenKeypad() => Open = true;
            public void CloseKeypad() => Open = false;
            public bool TryExecuteKeypadKey(KeypadKey key) { Pressed = key; return true; }
            public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => null;
            public void SetKeypadAsideForHandoff() { }
        }

        [Fact]
        public void NotationView_AnswersTheKKeyForThePianoRollsKeypad()
        {
            // D419 third amendment item 7 (his report 2026-11-26): the keypad a Shift-click on
            // the triangle opened would not close on K, because the K key looks for a keypad in
            // the window holding the keyboard and the Notation had none.
            RunOnStaThread(() =>
            {
                var view = new NotationView();
                var inScore = (DependencyObject)view.FindName("NotationHost");

                // No piano roll: the Notation offers no keypad, and K finds none from the score.
                view.RollKeypadSource = () => null;
                Assert.Null(KeypadShortcut.FindHost(inScore, null).Host);

                var roll = new StandInKeypad();
                view.RollKeypadSource = () => roll;
                var (host, focusIsInside) = KeypadShortcut.FindHost(inScore, null);
                Assert.Same(view, host);
                Assert.True(focusIsInside);

                // Opened by the Shift-click: K, finding it open, closes it.
                roll.Open = true;
                Assert.True(host!.IsKeypadOpen);
                host.CloseKeypad();
                Assert.False(roll.Open);

                // Shut: K opens it. A bare Enter does not reach a shut pad; a numpad key does.
                host.OpenKeypad();
                Assert.True(roll.Open);
                roll.Open = false;
                Assert.False(host.TryExecuteKeypadKey(KeypadKey.Enter));
                Assert.Null(roll.Pressed);
                Assert.True(host.TryExecuteKeypadKey(KeypadKey.Num4));
                Assert.Equal(KeypadKey.Num4, roll.Pressed);
                roll.Open = true;
                Assert.True(host.TryExecuteKeypadKey(KeypadKey.Enter));
                Assert.Equal(KeypadKey.Enter, roll.Pressed);

                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_D556_DrawsAPitchChangedInPlace_ThatNoBarAnnounced()
        {
            // His report 2026-11-29: "Changes in the piano roll window are not consistently
            // reflected in the notation window." A key number written straight onto the note,
            // as most of the roll's and the Event Properties window's edits do, with nothing
            // announced: the score is drawn again with the note on its new pitch.
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); }
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                            "the composition should be laid out through the host");

                ZyNote? note = null;
                foreach (var ch in composition.GetSurfaceChannelsByScoreOrder())
                {
                    note = composition.Measures[0].GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>()
                        .OrderBy(n => n.StartTime).FirstOrDefault();
                    if (note != null) break;
                }
                Assert.NotNull(note);
                bool Drawn(int key) => host.Bounds!.StaffSystems[0].Bars[0].Bars
                    .SelectMany(sb => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.BeatBounds>)sb.Beats)
                    .SelectMany(b => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)b.Notes ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                    .Any(nb => (int)nb.Note.RealValue == key);
                int target = note!.MidiNoteNum + 7;
                Assert.False(Drawn(target), "the test wants a key not already drawn in the first bar");

                note.MidiNoteNum = target;
                Assert.True(PumpUntil(() => { Layout(); return view.IsDrawn && host.Bounds != null && Drawn(target); }, 20000),
                            "the score should be drawn again with the note on its new pitch");
                view.Shutdown();
            });
        }

        [Fact]
        public void NotationView_DragsANoteheadOneStaffPositionUp_RebuildsTheScore_AndUndoes()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;

                var view = new NotationView();
                view.Measure(new Size(900, 600));
                view.Arrange(new Rect(0, 0, 900, 600));
                view.LoadFromPianoRoll(vm);
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                Assert.True(PumpUntil(() =>
                {
                    view.Measure(new Size(900, 600));
                    view.Arrange(new Rect(0, 0, 900, 600));
                    return host.Bounds != null;
                }, 20000), "the composition should be laid out through the host");

                // The first note of the score, its head, and the staff it sits on.
                var first = composition.Measures[0];
                ZyNote? note = null;
                foreach (var ch in composition.GetSurfaceChannelsByScoreOrder())
                {
                    note = first.GetChannelBar(ch.ChannelIndex)?.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).FirstOrDefault();
                    if (note != null) break;
                }
                Assert.NotNull(note);
                int original = note!.MidiNoteNum;
                var staffBar = host.Bounds!.StaffSystems[0].Bars[0].Bars
                    .First(sb => ((System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.BeatBounds>)sb.Beats)
                        .Any(b => ((System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)b.Notes ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                            .Any(nb => (int)nb.Note.RealValue == original)));
                var headBounds = ((System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.BeatBounds>)staffBar.Beats)
                    .SelectMany(b => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)b.Notes ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                    .First(nb => (int)nb.Note.RealValue == original).NoteHeadBounds;
                double cx = headBounds.X + headBounds.W / 2, cy = headBounds.Y + headBounds.H / 2;
                double step = staffBar.VisualBounds.H / 8.0;
                Assert.True(step > 1, $"a staff position should be more than a pixel, was {step}");

                // The step the view will take: one letter up under the key or mode in force.
                int expected = Zylafaun.Services.Editing.StaffLetterMap
                    .Resolve(composition, note.Channel, note.AbsoluteStartTime)
                    .Step(original, note.Accidental, 1);
                Assert.NotEqual(original, expected);

                // Press on the head (selects it), drag up by 1.2 positions, release.
                Assert.True(view.BeginPitchDragAt(new Point(cx, cy)), "a press on a notehead should arm the drag");
                Assert.Same(note, vm.SelectedNote);
                view.MovePitchDragTo(cy - 1.2 * step);
                Assert.Equal(expected, note.MidiNoteNum);
                view.EndPitchDrag();
                Assert.True(note.AlteredByUser);
                Assert.True(Zylafaun.Services.UndoRedoManager.Instance.CanUndo, "the drag should be recorded for undo");

                // The score rebuilt with the note on its new pitch.
                Assert.True(PumpUntil(() =>
                {
                    view.Measure(new Size(900, 600));
                    view.Arrange(new Rect(0, 0, 900, 600));
                    var bl = host.Bounds;
                    if (bl == null) return false;
                    return bl.StaffSystems[0].Bars[0].Bars
                        .SelectMany(sb => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.BeatBounds>)sb.Beats)
                        .SelectMany(b => (System.Collections.Generic.IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)b.Notes ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                        .Any(nb => (int)nb.Note.RealValue == expected);
                }, 20000), "the engraving should show the moved note");

                // Undo puts the bar back: the note at that start on that channel has its old pitch.
                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                var restored = composition.Measures[0].GetChannelBar(note.Channel)!.Events.OfType<ZyNote>()
                    .First(n => n.StartTime == note.StartTime);
                Assert.Equal(original, restored.MidiNoteNum);

                view.Shutdown();
            });
        }

        /// <summary>
        /// His report 2026-12-13: "When playback begins, the title lane is removed, and the score
        /// jumps up. We don't want that." From a piece at rest at its beginning, the first playing
        /// frames leave the title, and the first line, where they stood, under the zip and under
        /// the page turn.
        /// </summary>
        [Theory]
        [InlineData(Zylafaun.Services.Settings.NotationAdvance.Zip)]
        [InlineData(Zylafaun.Services.Settings.NotationAdvance.PageTurn)]
        public void PlaybackFromTheBeginning_LeavesTheTitleAndTheFirstLineWhereTheyStood(Zylafaun.Services.Settings.NotationAdvance advance)
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel { Composition = Composition.CreateTestComposition() };
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var scroll = (ScrollViewer)view.FindName("NotationScroll");
                var status = (TextBlock)view.FindName("StatusReadout");
                var feed = Zylafaun.Services.Playback.PlaybackPositionFeed.Instance;
                void Layout() { view.Measure(new Size(900, 700)); view.Arrange(new Rect(0, 0, 900, 700)); view.UpdateLayout(); }
                // TITLE_PICTURE_OUT names a folder: the view at rest and playing is drawn there.
                string? pictures = Environment.GetEnvironmentVariable("TITLE_PICTURE_OUT");
                void Picture(string name)
                {
                    if (string.IsNullOrEmpty(pictures)) return;
                    PumpUntil(() => { Layout(); return view.IsDrawn; }, 5000);
                    System.IO.Directory.CreateDirectory(pictures);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(900, 700, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(view);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using var file = System.IO.File.Create(System.IO.Path.Combine(pictures, $"{advance}-{name}.png"));
                    png.Save(file);
                }
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    view.SetAdvance(advance);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000), "laid out");
                    double FirstLine() => host.Systems[0].Top - scroll.VerticalOffset;
                    double atRest = FirstLine();
                    Assert.Equal(0, scroll.VerticalOffset);
                    Assert.True(atRest > 20, $"the title should stand above the first line, which is at {atRest}");
                    Picture("1-at-rest");

                    Assert.True(PumpUntil(() =>
                    {
                        feed.Publish(1, Zylafaun.Services.Playback.PlaybackContentSource.Composition);
                        Layout();
                        return status.Text.Contains("bars 1–") && host.IsLayoutCurrent;
                    }, 10000), $"the piece should play, the readout says: {status.Text}");
                    PumpUntil(() => { feed.Publish(2, Zylafaun.Services.Playback.PlaybackContentSource.Composition); Layout(); return false; }, 300);
                    Picture("2-playing");
                    Assert.Equal(atRest, FirstLine(), 1);
                    Assert.Equal(0, scroll.VerticalOffset);
                }
                finally
                {
                    feed.PublishStopped();
                    view.Shutdown();
                }
            });
        }

        /// <summary>His order 2026-12-13: an asset's title "should say 'asset:' and then give the
        /// name of the loaded asset"; a name changed in the Name box is taken up.</summary>
        [Fact]
        public void AnAssetsTitle_GivesItsName()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                vm.Mode = PianoRollViewModel.PianoRollMode.Asset;
                vm.LoadedItemName = "Kyrie orbis factor";
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var status = (TextBlock)view.FindName("StatusReadout");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                string? ScoreTitle() => (typeof(NotationView).GetField("_lastScore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(view) as AlphaTab.Model.Score)?.Title;
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null; }, 20000), "laid out");
                    Assert.Equal("Asset: Kyrie orbis factor", ScoreTitle());
                    Assert.StartsWith("Notation — Asset: ", status.Text);

                    vm.LoadedItemName = "Kyrie II";
                    Assert.True(PumpUntil(() => { Layout(); return ScoreTitle() == "Asset: Kyrie II"; }, 5000), $"the title should follow the name, was {ScoreTitle()}");
                }
                finally { view.Shutdown(); }
            });
        }

        /// <summary>His order 2026-12-13: "Yes, give the composition's title its name too". A piece
        /// that was never named shows no name; a name changed in the Name box is taken up.</summary>
        [Fact]
        public void ACompositionsTitle_GivesItsName()
        {
            RunOnStaThread(() =>
            {
                var composition = Composition.CreateTestComposition();
                composition.Title = Composition.DefaultTitle;
                var vm = new PianoRollViewModel { Composition = composition };
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var status = (TextBlock)view.FindName("StatusReadout");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                string? ScoreTitle() => (typeof(NotationView).GetField("_lastScore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(view) as AlphaTab.Model.Score)?.Title;
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null; }, 20000), "laid out");
                    Assert.Equal("Composition", ScoreTitle());

                    vm.LoadedItemName = "Aeolian seed 4";
                    Assert.True(PumpUntil(() => { Layout(); return ScoreTitle() == "Composition: Aeolian seed 4"; }, 5000), $"the title should follow the name, was {ScoreTitle()}");
                    Assert.StartsWith("Notation — Composition: ", status.Text);
                    Assert.DoesNotContain("Aeolian", status.Text);
                }
                finally { view.Shutdown(); }
            });
        }

        /// <summary>
        /// His report 2026-12-13: "The notation window is closed. It pops closed rather than fading
        /// out. Fix that." The window goes from opaque to transparent over half a second and then
        /// closes; handed to the docking system it goes at once; closed with its owner it goes with it.
        /// </summary>
        [Fact]
        public void TheNotationWindow_FadesOutAsItCloses_ButNotWhenItsViewWasHandedOn()
        {
            RunOnStaThread(() =>
            {
                NotationFloatingWindow Open(Window? owner = null)
                {
                    var w = new NotationFloatingWindow
                    {
                        Width = 400, Height = 300, Left = -3000, Top = -3000, ShowInTaskbar = false, ShowActivated = false, Owner = owner,
                    };
                    w.Show();
                    Assert.True(PumpUntil(() => w.Opacity >= 1.0 && w.IsLoaded, 5000), "the window should have faded in");
                    return w;
                }

                var window = Open();
                bool closed = false;
                window.Closed += (_, _) => closed = true;
                var clock = Stopwatch.StartNew();
                window.Close();
                Assert.False(closed, "the window should not be gone at once");
                bool sawHalf = false;
                Assert.True(PumpUntil(() => { sawHalf |= window.Opacity is > 0.1 and < 0.9; return closed; }, 5000), "the window should close");
                Assert.True(sawHalf, "the window should be seen part-way through its fade");
                Assert.InRange(clock.ElapsedMilliseconds, 400, 3000);

                var handed = Open();
                closed = false;
                handed.Closed += (_, _) => closed = true;
                var view = handed.ReleaseView();
                handed.Close();
                Assert.True(closed, "a window whose view was handed on should go at once");
                view.Shutdown();

                var owner = new Window { Width = 50, Height = 50, Left = -3000, Top = -3000, ShowInTaskbar = false, ShowActivated = false };
                owner.Show();
                var owned = Open(owner);
                closed = false;
                owned.Closed += (_, _) => closed = true;
                owner.Close();
                Assert.True(closed, "closed with its owner");
                PumpUntil(() => false, 800);   // the fade begun then ends without closing a window already gone
            });
        }

        [Fact]
        public void NotationView_D564_TheZip_ReadsAStillViewOfWholeLines_ThenMovesUpOneLineAtATime()
        {
            // His order 2026-12-04: "yes, build the zip page turn" (ISS-231; D299's second
            // behaviour: the finished line moves up, the next comes in below).
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var scroll = (ScrollViewer)view.FindName("NotationScroll");
                var status = (TextBlock)view.FindName("StatusReadout");
                var advance = (DropList)view.FindName("AdvanceList");
                var feed = Zylafaun.Services.Playback.PlaybackPositionFeed.Instance;
                const Zylafaun.Services.Playback.PlaybackContentSource Source = Zylafaun.Services.Playback.PlaybackContentSource.Composition;
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                // ZIP_PICTURE_OUT names a folder: the view is drawn there at each stage, for a
                // session to look at (nothing is written otherwise).
                string? pictures = Environment.GetEnvironmentVariable("ZIP_PICTURE_OUT");
                void Picture(string name)
                {
                    if (string.IsNullOrEmpty(pictures)) return;
                    PumpUntil(() => { Layout(); return view.IsDrawn; }, 5000);
                    System.IO.Directory.CreateDirectory(pictures);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(900, 600, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(view);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using var file = System.IO.File.Create(System.IO.Path.Combine(pictures, name + ".png"));
                    png.Save(file);
                }
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                                "the composition should be laid out through the host");

                    view.SetAdvance(Zylafaun.Services.Settings.NotationAdvance.Zip);
                    Assert.Equal("Zip", advance.SelectedItem);

                    // The lines stand below a gap at the top of the view, for the cursor's grab;
                    // the first has the title with it (2026-12-13).
                    double vh = scroll.ViewportHeight - NotationView.ZipTopGap;
                    var systems = Zylafaun.Services.Notation.NotationZipMap.WithTitle(host.Systems, NotationView.ZipTopGap - 12, vh);
                    Assert.NotEqual(host.Systems[0].Top, systems[0].Top);
                    int lastWhole = Zylafaun.Services.Notation.NotationZipMap.LastWholeSystem(systems, 0, vh);
                    Assert.True(lastWhole + 3 < systems.Count, $"the piece should run well past the view ({systems.Count} lines, {lastWhole + 1} in view)");

                    double At(int bar) => composition.Measures[bar].StartTime + 1;     // just inside the bar
                    double TopOffset(int top) => NotationView.OffsetWithTop(systems[top]);
                    bool sawSlide = false;
                    // The view publishes ~30 placements a second: keep publishing while waiting.
                    bool PlayUntil(double position, Func<bool> done, int ms = 5000) => PumpUntil(() =>
                    {
                        feed.Publish(position, Source);
                        sawSlide |= view.IsZipSliding;
                        Layout();
                        return done();
                    }, ms);
                    bool OffsetIs(double want) => Math.Abs(scroll.VerticalOffset - want) < 1.0;

                    // The first frame: the first line at the top of the view, whole lines only.
                    Assert.True(PlayUntil(At(0), () => OffsetIs(TopOffset(0))), $"the first line should stand at the top, offset {scroll.VerticalOffset}");
                    Assert.False(sawSlide, "the first placing is made at once");
                    if (Zylafaun.Services.Notation.NotationZipMap.WholeSystemsDepth(systems, 0, vh) < vh - 0.5)
                        Assert.True(view.IsZipCoverShown, "the part of the next line below the last whole line should be covered");
                    Assert.Contains($"bars 1–{systems[lastWhole].LastBar + 1} of 50", status.Text);
                    Picture("zip-1-first-lines");

                    // The cursor reads down the still view: on the last whole line nothing moves.
                    Assert.True(PlayUntil(At(systems[lastWhole].FirstBar), () => true));
                    PumpUntil(() => false, 200);
                    Layout();
                    Assert.True(OffsetIs(TopOffset(0)), $"the view should stand still while the cursor reads it, offset {scroll.VerticalOffset}");
                    Assert.False(sawSlide);

                    // On to the next line: everything slides up by one line.
                    int next = lastWhole + 1;
                    int top1 = Zylafaun.Services.Notation.NotationZipMap.TopFor(systems, next, 0, vh);
                    Assert.Equal(1, top1);
                    Assert.True(PlayUntil(At(systems[next].FirstBar), () => !view.IsZipSliding && OffsetIs(TopOffset(top1))),
                                $"the view should move up one line, offset {scroll.VerticalOffset}, wanted {TopOffset(top1)}");
                    Assert.True(sawSlide, "the step to the next line should be a slide");
                    Picture("zip-2-one-line-on");

                    // After it, going on from the last whole line in view is one more step, a slide
                    // that brings that line in whole. (Which line that is, and by how many lines the
                    // view moves, depends on the lines' heights: the first line carries the title,
                    // and a line taller than the one leaving needs more room. Since D566's room above
                    // every line, this piece's second step moves the view by two lines.)
                    sawSlide = false;
                    int beyond = Zylafaun.Services.Notation.NotationZipMap.LastWholeSystem(systems, top1, vh) + 1;
                    Assert.True(beyond < systems.Count, "the piece should run past the second view");
                    Assert.True(Zylafaun.Services.Notation.NotationZipMap.IsZipStep(systems, beyond, top1, vh));
                    int top2 = Zylafaun.Services.Notation.NotationZipMap.TopFor(systems, beyond, top1, vh);
                    Assert.True(top2 > top1, $"the view should move up ({top1} to {top2})");
                    Assert.True(beyond <= Zylafaun.Services.Notation.NotationZipMap.LastWholeSystem(systems, top2, vh), "the line read should be shown whole");
                    Assert.True(PlayUntil(At(systems[beyond].FirstBar), () => !view.IsZipSliding && OffsetIs(TopOffset(top2))),
                                $"the view should move up one more line, offset {scroll.VerticalOffset}");
                    Assert.True(sawSlide);

                    // A jump back (a restart): the view is placed at once, the first line at the top.
                    sawSlide = false;
                    Assert.True(PlayUntil(At(0), () => OffsetIs(TopOffset(0))), $"a restart should show the first line at the top, offset {scroll.VerticalOffset}");
                    Assert.False(sawSlide, "a jump back is not a slide");

                    // The last bar: the last line can stand at the bottom of the view (the room below the score).
                    int lastBar = composition.Measures.Count - 1;
                    int reading = Zylafaun.Services.Notation.NotationZipMap.SystemOfBar(systems, lastBar);
                    int topEnd = Zylafaun.Services.Notation.NotationZipMap.TopFor(systems, reading, 0, vh);
                    Assert.True(PlayUntil(At(lastBar), () => !view.IsZipSliding && OffsetIs(TopOffset(topEnd))),
                                $"the last line should be placed, offset {scroll.VerticalOffset}, wanted {TopOffset(topEnd)}");
                    Picture("zip-3-last-line");

                    // A stop: the cover goes, the view stays.
                    double stoppedAt = scroll.VerticalOffset;
                    feed.PublishStopped();
                    Layout();
                    Assert.False(view.IsZipCoverShown, "the cover should go at the stop");
                    Assert.True(OffsetIs(stoppedAt), "the view should stay where it stood at the stop");

                    // And back to the page turn.
                    view.SetAdvance(Zylafaun.Services.Settings.NotationAdvance.PageTurn);
                    Assert.Equal("Page turn", advance.SelectedItem);
                    Assert.Equal(Zylafaun.Services.Settings.NotationAdvance.PageTurn, view.Advance);
                }
                finally
                {
                    feed.PublishStopped();
                    view.Shutdown();
                }
            });
        }
    }
}
