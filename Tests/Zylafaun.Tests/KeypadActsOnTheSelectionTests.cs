using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report of 2026-12-24: "Decompose on the keypad has stopped working." A note could be
    /// drawn white in the piano roll while the keypad held nothing, or another note: after a
    /// click whose pointer slipped, after a drag, after a box drawn round one note, after an
    /// undo. The rule tested here: the keypad acts on the note drawn selected, and on no other.
    /// A real piano roll in an off-screen window, its keys pressed as buttons; one voice, half
    /// notes C5 D5 | E5 F5 | G5 A5.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class KeypadActsOnTheSelectionTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        [Fact]
        public void A_click_whose_pointer_slipped_selects_the_note_for_the_keypad()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                roll.Release(roll.Note(2), rowsUp: 0);
                Assert.Same(roll.Note(2), roll.Vm.SelectedNote);
                Assert.Equal(new[] { KeypadKey.Num2 }, roll.Vm.NoteKeypadLitKeys);

                roll.Press("BtnNum8");
                Assert.Equal("0:2:72 2:.5:74 2.5:.5:74 3:.5:74 3.5:.5:74 4:2:76", roll.Reading(0, 6));
            });
        }

        [Fact]
        public void A_click_whose_pointer_slipped_replaces_the_note_selected_before()
        {
            InRoll(RowStreamMode.Overwrite, roll =>
            {
                roll.Release(roll.Note(0), rowsUp: 0);
                roll.Release(roll.Note(2), rowsUp: 0);
                Assert.Same(roll.Note(2), Assert.Single(roll.Lane.SelectedEvents));
                Assert.Same(roll.Note(2), roll.Vm.SelectedNote);

                roll.Press("BtnNum4");
                Assert.Equal("0:2:72 2:1:74 4:2:76", roll.Reading(0, 6));   // the first note untouched
            });
        }

        [Fact]
        public void A_note_dragged_to_a_new_pitch_stays_selected_and_the_keypad_acts_on_it()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                roll.Release(roll.Note(0), rowsUp: 0);
                roll.Release(roll.Note(2), rowsUp: 3);
                Assert.Equal(77, roll.Note(2).MidiNoteNum);
                Assert.Same(roll.Note(2), Assert.Single(roll.Lane.SelectedEvents));
                Assert.Same(roll.Note(2), roll.Vm.SelectedNote);

                roll.Press("BtnNum4");
                Assert.Equal("0:2:72 2:1:77 3:1:77 4:2:76", roll.Reading(0, 6));
            });
        }

        [Fact]
        public void A_note_dragged_in_time_stays_selected_and_the_keypad_acts_on_it()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                // From beat 3 of bar 3 to beat 1 of bar 4, where nothing stands.
                var note = roll.Note(10);
                roll.Release(note, rowsUp: 0, quartersLater: 2);
                Assert.Equal(12 * Q, note.AbsoluteStartTime);
                Assert.Same(note, Assert.Single(roll.Lane.SelectedEvents));
                Assert.Same(note, roll.Vm.SelectedNote);

                roll.Press("BtnNum4");
                Assert.Equal("12:1:81 13:1:81", roll.Reading(12, 16));
            });
        }

        [Fact]
        public void A_box_round_one_note_selects_it_for_the_keypad()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                roll.Release(roll.Note(0), rowsUp: 0);
                roll.Box(roll.Note(2));
                Assert.Same(roll.Note(2), Assert.Single(roll.Lane.SelectedEvents));
                Assert.Same(roll.Note(2), roll.Vm.SelectedNote);

                roll.Press("BtnNum4");
                Assert.Equal("0:2:72 2:1:74 3:1:74 4:2:76", roll.Reading(0, 6));
            });
        }

        [Fact]
        public void A_group_dragged_and_brought_back_and_a_group_moved_stay_selected_whole()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                roll.Box(roll.Note(0), roll.Note(2));
                Assert.Equal(2, roll.Lane.SelectedEvents.Count);
                roll.Release(roll.Note(2), rowsUp: 0);
                Assert.Equal(2, roll.Lane.SelectedEvents.Count);
                roll.Release(roll.Note(2), rowsUp: 2);
                Assert.Equal(2, roll.Lane.SelectedEvents.Count);
                Assert.Equal("0:2:74 2:2:76 4:2:76", roll.Reading(0, 6));

                roll.Press("BtnNum4");
                Assert.Equal("0:1:74 1:1:74 2:1:76 3:1:76 4:2:76", roll.Reading(0, 6));
            });
        }

        [Fact]
        public void After_an_undo_the_keypad_holds_nothing_that_is_not_drawn_selected()
        {
            InRoll(RowStreamMode.Decompose, roll =>
            {
                roll.Release(roll.Note(2), rowsUp: 3);
                UndoRedoManager.Instance.Undo();
                roll.Pump();
                Assert.Equal(74, roll.Note(2).MidiNoteNum);
                Assert.Equal(roll.Lane.SelectedEvents.OfType<ZyNote>().SingleOrDefault(), roll.Vm.SelectedNote);
                Assert.Empty(roll.Lane.SelectedEvents);

                roll.Press("BtnNum4");   // it sets the next note's length, and changes no note
                Assert.Equal("0:2:72 2:2:74 4:2:76", roll.Reading(0, 6));
            });
        }

        // ── The roll ────────────────────────────────────────────────────

        private sealed class Roll
        {
            public required Window Window;
            public required PianoRollView View;
            public required PianoRollViewModel Vm;
            public required KeypadControl Pad;
            public required Composition Piece;

            public NoteChannelLane Lane => All<NoteChannelLane>(View).First(l => l.ChannelIndices?.Contains(Ch) == true);

            public ZyNote Note(int quarter) => Piece.Measures.SelectMany(m => m.GetChannelBar(Ch)?.Events.OfType<ZyNote>() ?? Enumerable.Empty<ZyNote>())
                .First(n => n.AbsoluteStartTime == (ulong)quarter * Q);

            public string Reading(int fromQuarter, int toQuarter) => string.Join(" ", Piece.Measures
                .SelectMany(m => m.GetChannelBar(Ch)?.Events.OfType<ZyNote>() ?? Enumerable.Empty<ZyNote>())
                .Where(n => n.AbsoluteStartTime >= (ulong)fromQuarter * Q && n.AbsoluteStartTime < (ulong)toQuarter * Q)
                .OrderBy(n => n.AbsoluteStartTime)
                .Select(n => FormattableString.Invariant($"{n.AbsoluteStartTime / (double)Q:0.###}:{(n.MetricChronons ?? 0) / (double)Q:#.###}:{n.MidiNoteNum}")));

            public void Pump() => KeypadActsOnTheSelectionTests.Pump(80);

            public void Press(string button)
            {
                ((Button)Pad.FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
            }

            /// <summary>
            /// The release of a drag begun on the note: its rectangle stands where the drag left
            /// it, by whole rows and whole quarters. Nothing moved is the click whose pointer slipped.
            /// </summary>
            public void Release(ZyNote note, int rowsUp, int quartersLater = 0)
            {
                var lane = Lane;
                var rect = All<Rectangle>(lane).First(r => ReferenceEquals(r.Tag, note));
                double left = Canvas.GetLeft(rect), top = Canvas.GetTop(rect), row = rect.Height + 2;
                void Set(string field, object? value) => typeof(NoteChannelLane).GetField(field, Priv)!.SetValue(lane, value);
                var origins = (System.Collections.IDictionary)typeof(NoteChannelLane).GetField("_groupDragOrigins", Priv)!.GetValue(lane)!;
                var contexts = (System.Collections.IDictionary)typeof(NoteChannelLane).GetField("_dragChannelContexts", Priv)!.GetValue(lane)!;
                var pitches = (System.Collections.IDictionary)typeof(NoteChannelLane).GetField("_dragChannelPitches", Priv)!.GetValue(lane)!;
                origins.Clear(); contexts.Clear(); pitches.Clear();
                if (lane.SelectedEvents.Count > 1 && lane.SelectedEvents.Contains(note))
                {
                    foreach (var e in lane.SelectedEvents)
                    {
                        var r = All<Rectangle>(lane).First(x => ReferenceEquals(x.Tag, e));
                        origins[e] = (e.AbsoluteStartTime, Canvas.GetLeft(r), Canvas.GetTop(r), (Rectangle?)r);
                    }
                    contexts[Ch] = PitchContextResolver.NeutralChromatic();
                    pitches[Ch] = lane.SelectedEvents.OfType<ZyNote>().Select(n => n.MidiNoteNum).ToList();
                }
                Set("_dragPitchContext", PitchContextResolver.NeutralChromatic());
                Set("_dragRect", rect); Set("_dragEvent", note);
                Set("_pendingDrag", false); Set("_isDragging", true);
                Set("_origLeft", left); Set("_origTop", top);
                Set("_origStartChronons", note.AbsoluteStartTime); Set("_dragInitialPitch", note.MidiNoteNum);
                Canvas.SetTop(rect, top - rowsUp * row);
                double perQuarter = (double)typeof(NoteChannelLane).GetMethod("GetPixelsPerChronon", Priv)!.Invoke(lane, null)! * Q;
                Canvas.SetLeft(rect, left + quartersLater * perQuarter);
                rect.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Pump();
            }

            /// <summary>A box drawn round the notes, without Shift, and let go of.</summary>
            public void Box(params ZyNote[] notes)
            {
                var lane = Lane;
                lane.ClearSelectionPublic();
                var rects = notes.Select(n => All<Rectangle>(lane).First(r => ReferenceEquals(r.Tag, n))).ToList();
                double left = rects.Min(Canvas.GetLeft) + 2, top = rects.Min(Canvas.GetTop) + 1;
                var box = new Rectangle
                {
                    Width = Math.Max(1, rects.Max(r => Canvas.GetLeft(r) + r.Width) - left - 3),
                    Height = Math.Max(1, rects.Max(r => Canvas.GetTop(r) + r.Height) - top - 1)
                };
                Canvas.SetLeft(box, left);
                Canvas.SetTop(box, top);
                typeof(NoteChannelLane).GetField("_selectionBox", Priv)!.SetValue(lane, box);
                typeof(NoteChannelLane).GetMethod("CompleteBoxSelection", Priv)!.Invoke(lane, null);
                Pump();
            }
        }

        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 5);
            var measures = comp.Measures.ToList();
            int[] pitches = { 72, 74, 76, 77, 79, 81 };
            for (int i = 0; i < pitches.Length; i++)
                NotePlacement.PlaceNote(measures, comp.ChannelCount, (ulong)(2 * i) * Q, pitches[i], new MetricLength(2), 90, Ch);
            comp.SoundfontOutputEnabled = false;
            comp.MidiOutputEnabled = false;
            return comp;
        }

        private static void InRoll(RowStreamMode entry, Action<Roll> body)
        {
            Exception? error = null;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    EnsureApplicationResources();
                    PianoRollStreamModeSetting.TestOverride = entry;
                    UndoRedoManager.Instance.Clear();
                    var comp = Piece();
                    var view = new PianoRollView();
                    window = new Window { Content = view, Width = 1600, Height = 900, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
                    window.Show();
                    Pump(200);
                    var vm = (PianoRollViewModel)view.DataContext;
                    vm.Composition = comp;
                    view.LoadComposition(comp);
                    Pump(300);
                    var pad = (KeypadControl)view.FindName("PianoKeypad");
                    pad.CurrentMode = vm.KeypadMode!;
                    Pump(50);
                    body(new Roll { Window = window, View = view, Vm = vm, Pad = pad, Piece = comp });
                }
                catch (Exception ex) { error = ex; }
                finally
                {
                    PianoRollStreamModeSetting.TestOverride = null;
                    UndoRedoManager.Instance.Clear();
                    try { window?.Close(); } catch { }
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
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

        private static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T found) yield return found;
                foreach (var below in All<T>(child)) yield return below;
            }
        }
    }
}
