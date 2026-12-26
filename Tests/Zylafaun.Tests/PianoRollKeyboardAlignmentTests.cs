using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-10-31: "There have been instances when there is content, and the
    /// piano keyboard does not properly match the note lanes." Measured in a real piano
    /// roll in an off-screen window: every key stood 2 pixels above its row (the room
    /// above the lane's frame), and with Pitch focus on, a rebuilt lane went back to all
    /// 88 rows while the keyboard kept the narrowed range. These tests open the real view
    /// and compare where middle C's key and middle C's row stand. Also D420: with no piece
    /// the roll shows its rows across the window, the keyboard beside them.
    /// The view reads the saved row height but the steps here never save one.
    ///
    /// <para>D562: run alone, beside no other test. Its steps make edits on the program's one
    /// undo history and read them back, and tests in other classes press undo on that same
    /// history; run beside them, an undo of theirs could take back an edit of this test's
    /// (or this test's edit theirs).</para>
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class PianoRollKeyboardAlignmentTests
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

        private static Composition Piece(int channels)
        {
            var comp = new Composition(surfaceChannelCount: channels, initialMeasureCount: 4);
            for (int ch = 1; ch <= channels; ch++)
                for (int m = 0; m < 4; m++)
                {
                    var bar = comp.Measures[m].GetChannelBar(ch)!;
                    for (int b = 0; b < 4; b++)
                        bar.AddEvent(new ZyNote((ulong)b * Q, Q, 55 + 3 * b + 2 * ch + m, channel: ch), comp);
                }
            return comp;
        }

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
        {
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var c = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                if (c is T t) yield return t;
                foreach (var d in FindVisualChildren<T>(c)) yield return d;
            }
        }

        private static NoteChannelLane Lane(PianoRollView view) => FindVisualChildren<NoteChannelLane>(view.DeepHost).Single();

        private static List<Rectangle> LaneRows(NoteChannelLane lane) =>
            ((Canvas)lane.FindName("RowBackgroundCanvas")).Children.OfType<Rectangle>().ToList();

        /// <summary>Middle C's key and middle C's row, as heights in the window.</summary>
        private static (double Key, double Row) MiddleC(Window w, PianoRollView view)
        {
            var keys = view.PianoKeysCanvas;
            var c4 = keys.Children.OfType<Rectangle>().Single(r => r.Tag is int midi && midi == 60);
            double key = keys.TransformToAncestor(w).Transform(new Point(0, Canvas.GetTop(c4))).Y;
            var lane = Lane(view);
            var bg = (Canvas)lane.FindName("RowBackgroundCanvas");
            var row = LaneRows(lane)[lane.VisiblePitchMax - 60];
            double rowY = bg.TransformToAncestor(w).Transform(new Point(0, Canvas.GetTop(row))).Y;
            return (key, rowY);
        }

        private static void AssertKeysBesideRows(Window w, PianoRollView view, string state)
        {
            var lane = Lane(view);
            // D421: the keys carry no names.
            Assert.Empty(view.PianoKeysCanvas.Children.OfType<TextBlock>());
            int keyCount = view.PianoKeysCanvas.Children.OfType<Rectangle>().Count();
            Assert.True(keyCount == LaneRows(lane).Count, $"{state}: {keyCount} keys beside {LaneRows(lane).Count} rows");
            var (key, row) = MiddleC(w, view);
            Assert.True(Math.Abs(key - row) < 0.01, $"{state}: middle C's key at {key:F2}, its row at {row:F2}");
        }

        private static void Open(PianoRollView view, Composition comp)
        {
            var vm = (PianoRollViewModel)view.DataContext;
            view.EnsureDefaultTempoCurve(comp);
            vm.Composition = comp;
            view.LoadComposition(comp);
            Pump(1200);
        }

        /// <summary>
        /// D420 third amendment: Composition and Performance are greyed in the Mode list
        /// until a composition is loaded. D422: the list is a drop list of three entries,
        /// the third the Asset submenu ("Asset Creation" until the third amendment), and
        /// its entries keep the drop list's own entry template under the greying
        /// triggers. Opens the list to have its entries
        /// made, reads each entry, and closes it. The list is opened by the call that
        /// holds it open until the pointer arrives, so the leave-watch does not roll it
        /// up while the pointer is elsewhere.
        /// </summary>
        private static void AssertModeEntries(PianoRollView view, bool compositionEntriesEnabled, string state)
        {
            var list = view.ModeSelector;
            list.OpenAndHoldUntilPointerArrives();
            Pump(300);
            Assert.Equal(
                new[] { PianoRollViewModel.ModeMenuComposition, PianoRollViewModel.ModeMenuPerformance, PianoRollViewModel.ModeMenuAsset },
                list.Items.Cast<object>().Select(i => i.ToString()));
            foreach (var item in list.Items)
            {
                var container = (ComboBoxItem)list.ItemContainerGenerator.ContainerFromItem(item);
                Assert.True(container != null, $"{state}: no entry made for {item}");
                Assert.True(container!.Template?.FindName("EntryBackground", container) != null, $"{state}: {item} lost the drop list's entry template");
                bool expected = item is PianoRollViewModel.ModeMenuComposition or PianoRollViewModel.ModeMenuPerformance
                    ? compositionEntriesEnabled
                    : true;
                Assert.True(container.IsEnabled == expected, $"{state}: {item} enabled={container.IsEnabled}, expected {expected}");
                Assert.Equal(item is DropListSubmenu, DropList.GetOpensSubmenu(container));
            }
            // D422 fifth amendment: with Composition and Performance greyed, Asset is the
            // only choice, so its kinds open with the list; with a piece loaded they wait
            // for a click on Asset.
            Assert.True(list.IsSubmenuOpen == !compositionEntriesEnabled,
                $"{state}: submenu open={list.IsSubmenuOpen} as the list opened");
            if (!compositionEntriesEnabled)
            {
                Assert.Equal(new[] { "Melody", "Motifs", "Rows", "Idée Fixe", "Leitmotifs" },
                    list.SubmenuEntries!.Items.Cast<object>().Select(i => i.ToString()));
                var asset = (ComboBoxItem)list.ItemContainerGenerator.ContainerFromItem(((PianoRollViewModel)view.DataContext).ModeMenuAssetEntry);
                Assert.True(DropList.GetIsSubmenuShown(asset), $"{state}: Asset not highlighted while its kinds show");
            }
            list.IsDropDownOpen = false;
            Pump(200);
        }

        private static MouseButtonEventArgs Press(RoutedEvent routedEvent) =>
            new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent };

        /// <summary>
        /// D422: a click on Asset opens the submenu of the five kinds to the right of the
        /// list, level with the entry, and selects nothing; a second click, or the pointer
        /// reaching another entry, closes it; a pick in it closes both lists, leaves the
        /// selection as it was and reports the kind. The view's own handler for the pick
        /// opens the modal name dialog, so it is set aside for the pick and put back.
        /// </summary>
        private static void AssertAssetSubmenu(PianoRollView view)
        {
            var list = view.ModeSelector;
            object before = list.SelectedItem;
            list.OpenAndHoldUntilPointerArrives();
            Pump(300);
            var owner = (ComboBoxItem)list.ItemContainerGenerator.ContainerFromItem(((PianoRollViewModel)view.DataContext).ModeMenuAssetEntry);

            var down = Press(UIElement.PreviewMouseDownEvent);
            owner.RaiseEvent(down);
            var up = Press(UIElement.PreviewMouseUpEvent);
            owner.RaiseEvent(up);
            Pump(300);
            Assert.True(down.Handled && up.Handled, "the click on Asset reached the entry's own selection");
            Assert.True(list.IsDropDownOpen, "the list closed on the click on Asset");
            Assert.True(list.IsSubmenuOpen, "no submenu opened");
            Assert.True(DropList.GetIsSubmenuShown(owner));
            Assert.Same(before, list.SelectedItem);

            var entries = list.SubmenuEntries!;
            Assert.Equal(new[] { "Melody", "Motifs", "Rows", "Idée Fixe", "Leitmotifs" }, entries.Items.Cast<object>().Select(i => i.ToString()));
            var first = (FrameworkElement)entries.ItemContainerGenerator.ContainerFromIndex(0);
            Point ownerTopRight = owner.PointToScreen(new Point(owner.ActualWidth, 0));
            Point firstTopLeft = first.PointToScreen(new Point(0, 0));
            double scale = System.Windows.Media.VisualTreeHelper.GetDpi(owner).DpiScaleY;
            Assert.True(firstTopLeft.X >= ownerTopRight.X - 0.5, $"submenu's first entry at x {firstTopLeft.X:F1}, the list's right edge at {ownerTopRight.X:F1}");
            Assert.True(Math.Abs(firstTopLeft.Y - ownerTopRight.Y) <= 1.5 * scale, $"submenu's first entry at y {firstTopLeft.Y:F1}, Asset at {ownerTopRight.Y:F1}");

            // D422 third amendment: the measure above passed while the submenu opened on
            // the LEFT for him — WPF mirrors PlacementMode.Right under Windows' right-handed
            // menu setting, and an off-screen window does not show it. So the placement
            // itself is read: the list's own callback, which that setting does not reach,
            // puts the submenu at the entry's right edge first, and on its left only when
            // the right has no room on the screen.
            var popup = (System.Windows.Controls.Primitives.Popup)list.Template.FindName("PART_SubmenuPopup", list);
            Assert.Equal(System.Windows.Controls.Primitives.PlacementMode.Custom, popup.Placement);
            Assert.NotNull(popup.CustomPopupPlacementCallback);
            var placements = popup.CustomPopupPlacementCallback(new Size(200, 150), new Size(270, 50), new Point(0, 0));
            Assert.Equal(270, placements[0].Point.X);
            Assert.Equal(-scale, placements[0].Point.Y);
            Assert.Equal(-200, placements[1].Point.X);

            owner.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
            Pump(100);
            Assert.False(list.IsSubmenuOpen, "a second click on Asset left the submenu open");
            Assert.False(DropList.GetIsSubmenuShown(owner));

            owner.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
            Pump(100);
            Assert.True(list.IsSubmenuOpen);
            var composition = (ComboBoxItem)list.ItemContainerGenerator.ContainerFromItem(PianoRollViewModel.ModeMenuComposition);
            composition.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseEnterEvent });
            Pump(100);
            Assert.False(list.IsSubmenuOpen, "the pointer on Composition left the submenu open");

            var pickedField = typeof(DropList).GetField(nameof(DropList.SubmenuEntryPicked),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            object? viewHandler = pickedField.GetValue(list);
            pickedField.SetValue(list, null);
            DropListSubmenuPickedEventArgs? picked = null;
            list.SubmenuEntryPicked += (_, e) => picked = e;
            try
            {
                owner.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
                Pump(100);
                var motifs = (ContentPresenter)entries.ItemContainerGenerator.ContainerFromIndex(1);
                var text = FindVisualChildren<TextBlock>(motifs).First();
                // The general release, as input raises it: each element on its way down
                // re-raises it as the left-button release (a direct event) on itself.
                var pick = Press(UIElement.PreviewMouseUpEvent);
                text.RaiseEvent(pick);
                Pump(300);
                Assert.True(picked?.Entry is PianoRollViewModel.AssetKindMenuEntry { Kind: Zylafaun.Views.Dialogs.AssetKind.Motif },
                    $"picked {picked?.Entry ?? "nothing"}");
                Assert.False(list.IsDropDownOpen, "the list stayed open after the pick");
                Assert.False(list.IsSubmenuOpen, "the submenu stayed open after the pick");
                Assert.Same(before, list.SelectedItem);
            }
            finally
            {
                pickedField.SetValue(list, viewHandler);
            }
        }

        /// <summary>
        /// D422: the name dialog. Continue stands at the far right, Cancel to its left;
        /// Continue is greyed while the box is blank; a name a saved asset carries is
        /// refused, letter case ignored, and the window stays open; another is accepted.
        /// The saved assets are only read — when there are none, the refusal half is
        /// left to the name check's own test below.
        /// </summary>
        private static void AssertNameDialog()
        {
            Zylafaun.Views.Dialogs.NewAssetNameDialog.LastMeterDisplay = null;   // as when the program starts
            Zylafaun.Views.Dialogs.NewAssetNameDialog.LastKey = null;
            var dlg = new Zylafaun.Views.Dialogs.NewAssetNameDialog("motif")
            {
                Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            string? refused = null;
            dlg.ShowRefusal = r => refused = r;
            dlg.Show();
            try
            {
                Pump(300);
                Assert.Equal("New motif", dlg.DialogTitle);   // D475: it asks more than the name
                var cancel = FindVisualChildren<Button>(dlg).Single(b => Equals(b.Content, "Cancel"));
                double continueLeft = dlg.ContinueButton.TransformToAncestor(dlg).Transform(new Point(0, 0)).X;
                double cancelLeft = cancel.TransformToAncestor(dlg).Transform(new Point(0, 0)).X;
                Assert.True(continueLeft > cancelLeft, "Continue is not to the right of Cancel");

                Assert.False(dlg.ContinueButton.IsEnabled);
                dlg.NameText = "   ";
                Assert.False(dlg.ContinueButton.IsEnabled);

                string? saved = Zylafaun.Services.MelodyAssetManager.Instance.GetAll()
                    .Select(a => a.ResourceNameId).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n) && n.ToUpperInvariant() != n);
                if (saved != null)
                {
                    dlg.NameText = " " + saved.ToUpperInvariant() + " ";
                    Assert.True(dlg.ContinueButton.IsEnabled);
                    Assert.False(dlg.TryAccept());
                    Assert.True(refused != null && refused.Contains("already exists"), $"refusal: {refused}");
                    Assert.True(dlg.IsVisible);
                }

                // D475: the time signature opens on 4/4, the key on C major; a pick of 3/4
                // and E-flat minor is what the accepted window hands back.
                Assert.Equal(new TimeSignature(4, 4), dlg.MeterEntries[dlg.MeterIndex].Meter.Signature);
                int threeFour = dlg.MeterEntries.ToList().FindIndex(c => c.Meter.Signature == new TimeSignature(3, 4));
                Assert.True(threeFour >= 0, "no 3/4 in the time-signature list");
                dlg.MeterIndex = threeFour;
                dlg.ChooseKey(Array.IndexOf(Zylafaun.Services.Notation.KeySignatureSpelling.Letters, "E"), -1, minor: true);

                string fresh = "zz name check " + Guid.NewGuid().ToString("N");
                dlg.NameText = "  " + fresh + " ";
                Assert.True(dlg.TryAccept());
                Assert.Equal(fresh, dlg.AssetName);
                Assert.Equal(new TimeSignature(3, 4), dlg.AssetMeter.Signature);
                Assert.Equal(new KeySignature(2, -1, "Minor"), dlg.AssetKey);   // E-flat minor (letter 2 = E)

                // D475 first amendment: the next window opens on that pick.
                var next = new Zylafaun.Views.Dialogs.NewAssetNameDialog("motif");
                try
                {
                    Assert.Equal(new TimeSignature(3, 4), next.MeterEntries[next.MeterIndex].Meter.Signature);
                    next.NameText = "zz next " + Guid.NewGuid().ToString("N");
                    Assert.True(next.TryAccept());
                    Assert.Equal(new KeySignature(2, -1, "Minor"), next.AssetKey);
                    Assert.Equal(ChromaticSpelling.Flats, next.AssetSpelling);   // D475 second amendment: flats first
                }
                finally { next.Close(); }

                // D475 second amendment: the church modes are offered after Major and Minor,
                // and the Accidentals list hands back sharps when chosen; the next window opens on both.
                Assert.Equal(new[] { "Major", "Minor", "Ionian", "Dorian", "Phrygian", "Lydian", "Mixolydian", "Aeolian", "Locrian" },
                    Zylafaun.Views.Dialogs.NewAssetNameDialog.Modes);
                var modal = new Zylafaun.Views.Dialogs.NewAssetNameDialog("melody");
                try
                {
                    modal.ChooseKey(Array.IndexOf(Zylafaun.Services.Notation.KeySignatureSpelling.Letters, "D"), 0, "Dorian");
                    modal.SpellingChoice = ChromaticSpelling.Sharps;
                    modal.NameText = "zz modal " + Guid.NewGuid().ToString("N");
                    Assert.True(modal.TryAccept());
                    Assert.Equal("Dorian", modal.AssetKey.Mode);
                    Assert.Equal(1, modal.AssetKey.TonicLetter);   // D
                    Assert.Equal(ChromaticSpelling.Sharps, modal.AssetSpelling);
                }
                finally { modal.Close(); }
                var again = new Zylafaun.Views.Dialogs.NewAssetNameDialog("melody");
                try
                {
                    again.NameText = "zz again " + Guid.NewGuid().ToString("N");
                    Assert.True(again.TryAccept());
                    Assert.Equal("Dorian", again.AssetKey.Mode);
                    Assert.Equal(ChromaticSpelling.Sharps, again.AssetSpelling);
                }
                finally { again.Close(); }
            }
            finally
            {
                dlg.Close();
                Zylafaun.Views.Dialogs.NewAssetNameDialog.LastMeterDisplay = null;
                Zylafaun.Views.Dialogs.NewAssetNameDialog.LastKey = null;
                Zylafaun.Views.Dialogs.NewAssetNameDialog.LastSpelling = null;
            }
        }

        /// <summary>
        /// D422 first amendment: a piece loaded over an asset holding unsaved notes puts
        /// the roll in Composition mode and sets the asset aside, as it stands. D422 third
        /// amendment: a click on the Mode list's Asset then opens no submenu; the list
        /// closes and the "Begin a new asset?" box is asked — Cancel changes nothing,
        /// Resume returns to the asset, Discard it drops the notes, so nothing comes back,
        /// and opens the list again with the kinds showing. A piece loaded over an asset
        /// with nothing unsaved switches without a word. The view's own handler for the
        /// set-aside opens a modal message box, so it is set aside here, and the box is
        /// answered through <see cref="PianoRollView.AnswerSetAsideQuestion"/>.
        /// </summary>
        private static void AssertAssetSetAsideByALoadedPiece(PianoRollView view, PianoRollViewModel vm)
        {
            var setAsideField = typeof(PianoRollViewModel).GetField(nameof(PianoRollViewModel.AssetSetAsideForComposition),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            object? viewHandler = setAsideField.GetValue(vm);
            setAsideField.SetValue(vm, null);
            PianoRollViewModel.AssetSetAsideEventArgs? told = null;
            vm.AssetSetAsideForComposition += (_, e) => told = e;
            var list = view.ModeSelector;
            int asked = 0;
            int answer = -1;
            view.AnswerSetAsideQuestion = () => { asked++; return answer; };
            void ClickAsset()
            {
                list.OpenAndHoldUntilPointerArrives();
                Pump(300);
                var owner = (ComboBoxItem)list.ItemContainerGenerator.ContainerFromItem(vm.ModeMenuAssetEntry);
                owner.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
                owner.RaiseEvent(Press(UIElement.PreviewMouseUpEvent));
                Pump(400);
            }
            try
            {
                Assert.True(view.BeginNamedAsset(Zylafaun.Views.Dialogs.AssetKind.Motif, "set aside"));
                Pump(400);
                Assert.NotNull(vm.InputWorkspace!.AddNote(0UL, 64, MetricLength.Quarter));
                Assert.True(vm.HasUnsavedAssetWork);
                Assert.False(vm.HasSetAsideAsset, "an asset on screen counted as set aside");

                var piece = Piece(2);
                piece.Title = "Loaded piece";
                Open(view, piece);
                Assert.True(vm.IsCompositionMode, $"mode {vm.Mode} after a piece was loaded over the asset");
                Assert.Equal(PianoRollViewModel.ModeMenuComposition, view.ModeSelector.SelectedItem);
                Assert.Equal("set aside", told?.AssetName);
                Assert.Equal("Loaded piece", told?.CompositionTitle);
                Assert.True(vm.HasSetAsideAsset);

                // Cancel: the list closes, no submenu, nothing changes.
                answer = 2;
                ClickAsset();
                Assert.Equal(1, asked);
                Assert.False(list.IsDropDownOpen, "the list stayed open over the question");
                Assert.False(list.IsSubmenuOpen, "the submenu opened in place of the question");
                Assert.True(vm.IsCompositionMode);
                Assert.True(vm.HasSetAsideAsset, "Cancel dropped the set-aside asset");

                // Resume: the asset comes back with its note.
                answer = 0;
                ClickAsset();
                Assert.Equal(2, asked);
                Assert.True(vm.IsAssetMode);
                Assert.Equal("set aside", vm.LoadedItemName);
                Assert.Single(vm.InputWorkspace!.GetSoundingNotes());
                Assert.Same(vm.ModeMenuAssetEntry, view.ModeSelector.SelectedItem);
                Assert.False(list.IsDropDownOpen);

                // In Asset mode a click on Asset opens the kinds, unasked.
                ClickAsset();
                Assert.Equal(2, asked);
                Assert.True(list.IsSubmenuOpen, "no submenu in Asset mode");
                list.IsDropDownOpen = false;
                Pump(200);

                // D422 second amendment: D383's box, left for a composition, offers
                // "Keep as work in progress"; that answer leaves the mode without a
                // discard, so the asset stands set aside.
                Assert.Equal(new[] { "Save the asset", "Keep as work in progress", "Leave and discard it" },
                    PianoRollView.LeavingAssetChoices(offerSetAside: true));
                Assert.Equal(new[] { "Save the asset", "Leave and discard it" },
                    PianoRollView.LeavingAssetChoices(offerSetAside: false));
                vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
                Pump(400);
                Assert.True(vm.HasSetAsideAsset, "work in progress was not kept");

                // Discard it: the notes go, and the list opens again with the kinds.
                answer = 1;
                ClickAsset();
                Assert.Equal(3, asked);
                Assert.False(vm.HasSetAsideAsset, "discarded notes still stand set aside");
                Assert.True(vm.IsCompositionMode);
                Assert.True(list.IsDropDownOpen, "the list did not come back after Discard it");
                Assert.True(list.IsSubmenuOpen, "the kinds did not show after Discard it");
                Assert.Equal(new[] { "Melody", "Motifs", "Rows", "Idée Fixe", "Leitmotifs" },
                    list.SubmenuEntries!.Items.Cast<object>().Select(i => i.ToString()));
                list.IsDropDownOpen = false;
                Pump(200);

                told = null;
                vm.Mode = PianoRollViewModel.PianoRollMode.Asset;
                Pump(400);
                Assert.Empty(vm.InputWorkspace!.GetSoundingNotes());
                Open(view, Piece(3));
                Assert.True(vm.IsCompositionMode);
                Assert.Null(told);
            }
            finally
            {
                setAsideField.SetValue(vm, viewHandler);
                view.AnswerSetAsideQuestion = null;
            }
        }

        [Fact]
        public void NewAssetNameRefusal_RefusesBlankAndTakenNames()
        {
            Func<string, bool> taken = n => string.Equals(n.Trim(), "Theme", StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(PianoRollViewModel.NewAssetNameRefusal("  ", taken));
            Assert.Contains("already exists", PianoRollViewModel.NewAssetNameRefusal("theme", taken));
            Assert.Contains("already exists", PianoRollViewModel.NewAssetNameRefusal(" THEME ", taken));
            Assert.Null(PianoRollViewModel.NewAssetNameRefusal("Theme 2", taken));
        }

        private sealed class BindingErrorCollector : System.Diagnostics.TraceListener
        {
            public readonly List<string> Messages = new();
            public override void Write(string? message) { }
            public override void WriteLine(string? message) { if (message != null) Messages.Add(message); }
        }

        /// <summary>
        /// His report 2026-11-05: at the end of a piece "I could only grab the tabbed window
        /// on the right" — the last bar ended flush with the roll's right side. With a piece
        /// open the roll scrolls on past the last note's end by the trailing room.
        /// </summary>
        private static void AssertTrailingRoom(PianoRollView view, string state)
        {
            var canvas = (Canvas)Lane(view).FindName("NotesCanvas");
            var lastEnd = canvas.Children.OfType<Rectangle>().Where(r => r.Tag is ZyNote)
                .Max(r => r.TransformToAncestor(view.TimelineContentHost).Transform(new Point(r.Width, 0)).X);
            double extent = view.TimelineScrollViewer.ExtentWidth;
            Assert.True(lastEnd + PianoRollView.TrailingRoomPx <= extent + 0.5,
                $"{state}: the last note ends at {lastEnd:F1}, the roll scrolls to {extent:F1}");
        }

        /// <summary>
        /// His report 2026-11-12: "I can no longer slide the terminals of a span." The place an
        /// end could be taken hold of lay 4 pixels right of the gold line drawn for it (a press
        /// was read without the cursor lane's margin). A press on the line, or a little to
        /// either side of it, now reaches that end; one well clear of it does not.
        /// </summary>
        private static void AssertSpanEndsReachWhereDrawn(PianoRollView view)
        {
            var span = Zylafaun.Models.Spans.MarkedSpans.EditSpan;
            ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            try
            {
                // D480 fifth amendment: with the first end alone, a downward chevron stands
                // with its point on that end; it goes when the second end is marked.
                span.SetStart(4 * q);
                Pump(200);
                var chevron = view.MarkerTrianglesCanvas.Children.OfType<Polygon>()
                    .Where(p => Equals(p.Tag, PianoRollView.EditSpanChevronTag)).ToList();
                Assert.Single(chevron);
                var firstEndLine = view.MarkerBarsCanvas.Children.OfType<Line>()
                    .Single(l => l.Stroke is System.Windows.Media.SolidColorBrush b && b.Color == System.Windows.Media.Color.FromRgb(0xE0, 0xA0, 0x00));
                foreach (var stroke in chevron)
                {
                    // Base left, base right, then the point: on the end's place, turned down,
                    // and narrower than an equilateral triangle (height over 0.866 of the base).
                    Assert.Equal(firstEndLine.X1, stroke.Points[2].X, 3);
                    double baseWidth = stroke.Points[1].X - stroke.Points[0].X;
                    double height = stroke.Points[2].Y - stroke.Points[0].Y;
                    Assert.Equal(stroke.Points[0].Y, stroke.Points[1].Y, 3);
                    Assert.True(height > 0.866 * baseWidth, "the triangle points down and is narrower than equilateral");
                }

                // D480 sixth amendment: the lone first end is within reach on its triangle and
                // moves when dragged; the triangle follows it.
                double firstX = view.MarkerLaneContentX(firstEndLine.X1);
                Assert.Equal(4 * q, view.EditSpanEndNear(firstX + 3));
                // Timeline x is proportional to time, so half as far again is quarter 6.
                Assert.True(view.MoveLoneEditSpanEndTo(firstX * 1.5));
                Assert.Equal(6 * q, span.Start);
                Assert.False(span.HasEnd);
                Pump(200);
                var moved = view.MarkerTrianglesCanvas.Children.OfType<Polygon>()
                    .Single(p => Equals(p.Tag, PianoRollView.EditSpanChevronTag));
                Assert.True(moved.Points[2].X > chevron[0].Points[2].X, "the triangle follows the dragged end");

                span.Set(4 * q, 12 * q);
                Pump(200);
                Assert.False(view.MoveLoneEditSpanEndTo(firstX), "a finished span has no lone end to move");
                Assert.DoesNotContain(view.MarkerTrianglesCanvas.Children.OfType<Polygon>(),
                    p => Equals(p.Tag, PianoRollView.EditSpanChevronTag));
                var lines = view.MarkerBarsCanvas.Children.OfType<Line>()
                    .Where(l => l.Stroke is System.Windows.Media.SolidColorBrush b && b.Color == System.Windows.Media.Color.FromRgb(0xE0, 0xA0, 0x00))
                    .OrderBy(l => l.X1).ToList();
                Assert.Equal(2, lines.Count);
                foreach (var (line, end) in new[] { (lines[0], 4 * q), (lines[1], 12 * q) })
                {
                    foreach (double off in new[] { -4.0, 0.0, 4.0 })
                        Assert.Equal(end, view.EditSpanEndNear(view.MarkerLaneContentX(line.X1 + off)));
                    Assert.Null(view.EditSpanEndNear(view.MarkerLaneContentX(line.X1 + 9)));
                    Assert.Null(view.EditSpanEndNear(view.MarkerLaneContentX(line.X1 - 9)));
                }

                // His report 2026-11-12: below a zoom of 38.5% a click was read as if the
                // roll stood at 38.5% (a floor in the pixels-per-time reckoning), so the end
                // he clicked at bar 21 landed in bar 19. At 20% a press on a drawn end
                // reaches it, and a press twice as far along is read as twice the time.
                SetZoom(view, 0.2);
                span.Clear();
                span.SetStart(4 * q);
                Pump(200);
                var lowZoomLine = view.MarkerBarsCanvas.Children.OfType<Line>()
                    .Single(l => l.Stroke is System.Windows.Media.SolidColorBrush b && b.Color == System.Windows.Media.Color.FromRgb(0xE0, 0xA0, 0x00));
                double lowX = view.MarkerLaneContentX(lowZoomLine.X1);
                Assert.Equal(4 * q, view.EditSpanEndNear(lowX));
                Assert.True(view.MoveLoneEditSpanEndTo(lowX * 2));
                Assert.Equal(8 * q, span.Start);

                // His report 2026-11-12: "Control-Z doesn't work on the span adjustments/
                // settings." Each Ctrl+click mark is one undo step, and redo puts it back.
                var history = Zylafaun.Services.UndoRedoManager.Instance;
                span.Clear();
                history.Clear();
                view.MarkEditSpanEndAt(4 * q);
                view.MarkEditSpanEndAt(12 * q);
                Assert.True(span.IsSet);
                history.Undo();
                Assert.Equal(4 * q, span.Start);
                Assert.False(span.HasEnd);
                history.Undo();
                Assert.False(span.HasStart || span.HasEnd);
                Assert.False(history.CanUndo);
                history.Redo();
                history.Redo();
                Assert.Equal(4 * q, span.Start);
                Assert.Equal(12 * q, span.End);
                // A new span over a set one: one step back gives the old span whole.
                view.MarkEditSpanEndAt(8 * q);
                Assert.Equal(8 * q, span.Start);
                Assert.False(span.HasEnd);
                history.Undo();
                Assert.Equal(4 * q, span.Start);
                Assert.Equal(12 * q, span.End);
                history.Clear();
            }
            finally
            {
                span.Clear();
                SetZoom(view, 1.0);
            }
        }

        /// <summary>Sets the roll's horizontal zoom and redraws it, as the W + wheel zoom does.</summary>
        private static void SetZoom(PianoRollView view, double scale)
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(PianoRollView).GetField("_horizontalScale", flags)!.SetValue(view, scale);
            typeof(PianoRollView).GetMethod("ApplyHorizontalZoom", flags)!.Invoke(view, null);
            Pump(300);
        }

        private static Window OffScreen(PianoRollView view, double width, double height) =>
            new Window
            {
                Content = view, Width = width, Height = height, Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
            };

        // One test, one view, one thread: a second piano roll built on a second thread in
        // the same run (the keypad coordinator and other program-wide registers keep the
        // first) took the test host down.
        [Fact]
        public void KeysStandBesideTheirRows_AndWithNoPieceTheRowsFillTheWindow()
        {
            RunOnStaThread(() =>
            {
                // The app throws on any binding error in its debug build; the Mode list's
                // greyed entries bind to the list's view model and must report none.
                var bindingErrors = new BindingErrorCollector();
                System.Diagnostics.PresentationTraceSources.Refresh();
                System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(bindingErrors);
                System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level = System.Diagnostics.SourceLevels.Warning;
                var view = new PianoRollView();
                var w = OffScreen(view, 1600, 1000);
                try
                {
                    w.Show();
                    Pump(800);
                    AssertEmptyRollFills(w, view, "first opened");
                    AssertModeEntries(view, compositionEntriesEnabled: false, "no piece loaded");
                    // D422 first amendment: with no composition the list shows Asset.
                    var vm = (PianoRollViewModel)view.DataContext;
                    Assert.Same(vm.ModeMenuAssetEntry, view.ModeSelector.SelectedItem);
                    // D495: the roll opens with Snap on, its button lit.
                    Assert.True(vm.SnapEnabled, "Snap is on when the roll opens");
                    Assert.True(FindVisualChildren<System.Windows.Controls.Primitives.ToggleButton>(view)
                        .Any(b => b.IsChecked == true && System.Windows.Data.BindingOperations.GetBinding(b, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.Path?.Path == "SnapEnabled"),
                        "the Snap button shows on");

                    Open(view, Piece(2));
                    AssertModeEntries(view, compositionEntriesEnabled: true, "a piece loaded");
                    Assert.Equal(PianoRollViewModel.ModeMenuComposition, view.ModeSelector.SelectedItem);
                    AssertAssetSubmenu(view);
                    AssertNameDialog();
                    AssertKeysBesideRows(w, view, "opened");
                    AssertTrailingRoom(view, "a piece opened");
                    AssertSpanEndsReachWhereDrawn(view);
                    AssertSharedCursorDrag(view, vm);
                    AssertPhraseTakesTurns(view, vm);
                    AssertSharedSelection(view, vm);
                    AssertOperationsFromAnotherSurface(view, vm);
                    AssertNotationSpanLane(view, vm);
                    AssertNotationBoxSelection(view, vm);
                    TranspositionStripChecks.Run(view, vm, Pump);   // D577
                    PointerPlaceKeysTests.CheckRoll(view, Lane(view));   // D579

                    view.TimelineScrollViewer.ScrollToVerticalOffset(100000);
                    Pump(300);
                    AssertKeysBesideRows(w, view, "scrolled to the bottom");

                    view.PitchFocusToggle.IsChecked = true;
                    Pump(500);
                    Assert.True(Lane(view).VisiblePitchMax < 108);
                    AssertKeysBesideRows(w, view, "pitch focus on");

                    view.DeepHost.IsExpanded = false;
                    Pump(200);
                    view.DeepHost.IsExpanded = true;
                    Pump(500);
                    AssertKeysBesideRows(w, view, "pitch focus on, lanes rebuilt");

                    Open(view, Piece(3));
                    Assert.True(Lane(view).VisiblePitchMax < 108);
                    AssertKeysBesideRows(w, view, "pitch focus on, another piece opened");

                    view.PitchFocusToggle.IsChecked = false;
                    Pump(500);
                    AssertKeysBesideRows(w, view, "pitch focus off");

                    view.PitchFocusToggle.IsChecked = true;
                    Pump(500);
                    ((PianoRollViewModel)view.DataContext).Composition = null;
                    view.UnloadComposition();
                    Pump(1200);
                    Assert.False(view.PitchFocusToggle.IsChecked == true);
                    AssertEmptyRollFills(w, view, "after the piece was cleared");
                    AssertModeEntries(view, compositionEntriesEnabled: false, "after the piece was cleared");
                    Assert.Same(vm.ModeMenuAssetEntry, view.ModeSelector.SelectedItem);

                    w.Width = 1100;
                    w.Height = 700;
                    Pump(800);
                    AssertEmptyRollFills(w, view, "after the window was made smaller");

                    // His report 2026-10-31: back in Composition mode from an asset scrolled
                    // sideways, the rows stopped a fifth short of the window's right side.
                    // D422: the name accepted, the asset begins and the list shows Asset.
                    Assert.True(view.BeginNamedAsset(Zylafaun.Views.Dialogs.AssetKind.Motif, "test"));
                    Pump(600);
                    Assert.True(vm.IsAssetMode);
                    Assert.Equal("test", vm.LoadedItemName);
                    Assert.Equal(Zylafaun.Views.Dialogs.AssetKind.Motif, vm.AssetCreationKind);
                    Assert.Same(vm.ModeMenuAssetEntry, view.ModeSelector.SelectedItem);
                    view.TimelineScrollViewer.ScrollToHorizontalOffset(300);
                    Pump(300);
                    Assert.True(view.TimelineScrollViewer.HorizontalOffset > 0);
                    vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
                    Pump(800);
                    Assert.Equal(0.0, view.TimelineScrollViewer.HorizontalOffset);
                    Assert.True(view.TimelineScrollViewer.ExtentWidth <= view.TimelineScrollViewer.ViewportWidth + 0.5);
                    AssertEmptyRollFills(w, view, "back in Composition mode from an asset scrolled sideways");
                    vm.Mode = PianoRollViewModel.PianoRollMode.Performance;
                    Pump(600);
                    AssertEmptyRollFills(w, view, "in Performance mode with no piece");
                    Assert.Same(vm.ModeMenuAssetEntry, view.ModeSelector.SelectedItem);

                    AssertAssetSetAsideByALoadedPiece(view, vm);
                    TranspositionStripChecks.Probe(view, vm, piece => Open(view, piece), Pump);
                    CadenceBoxTests.CheckRoll(view, vm, piece => Open(view, piece), Pump);   // C50 seventh amendment

                    var modeListErrors = bindingErrors.Messages
                        .Where(m => m.Contains("HasComposition", StringComparison.Ordinal) || m.Contains("ComboBox", StringComparison.Ordinal))
                        .ToList();
                    Assert.True(modeListErrors.Count == 0, "binding errors: " + string.Join(" | ", modeListErrors));
                }
                finally
                {
                    w.Close();
                    System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Remove(bindingErrors);
                }
            });
        }

        /// <summary>
        /// D419 third amendment (his words 2026-11-25: the cursor is to behave alike in the
        /// piano roll and the Notation): the Notation's grab runs the roll's own cursor drag.
        /// The press and the release tell the listeners as the handle's do, each move puts the
        /// roll's cursor at the position given, and the release restores the status line.
        /// Kept in this file's one test: a second piano roll in a run takes the test host down.
        /// </summary>
        /// <summary>
        /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
        /// window yet"): a group selected from another window is the roll's selection, and the
        /// roll's own selection, changed in a lane, is announced with its whole group.
        /// </summary>
        private static void AssertSharedSelection(PianoRollView view, PianoRollViewModel vm)
        {
            var lane = Lane(view);
            var comp = vm.Composition!;
            var notes = comp.Measures[1].GetChannelBar(1)!.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToList();
            var other = comp.Measures[2].GetChannelBar(2)!.Events.OfType<ZyNote>().First();
            int notices = 0;
            System.ComponentModel.PropertyChangedEventHandler count = (_, e) =>
            {
                if (e.PropertyName == nameof(PianoRollViewModel.SelectedEvents)) notices++;
            };
            vm.PropertyChanged += count;
            try
            {
                // Two notes of one voice and one of the other, selected from another window.
                vm.SelectEvents(new ChannelEvent[] { notes[0], notes[1], other }, additive: false);
                Pump(100);
                Assert.Equal(3, lane.SelectedEvents.Count);
                Assert.Equal(3, vm.SelectedEvents.Count);
                Assert.Null(vm.SelectedRest);

                // One more added; then one alone in their place: the single fields follow.
                vm.SelectEvents(new ChannelEvent[] { notes[2] }, additive: true);
                Assert.Equal(4, lane.SelectedEvents.Count);
                vm.SelectEvents(new ChannelEvent[] { other }, additive: false);
                Assert.Same(other, Assert.Single(lane.SelectedEvents));
                Assert.Same(other, vm.SelectedNote);

                // The roll's own change (Esc in the roll clears the lane) is announced, and the
                // group read from the view-model is the lane's.
                notices = 0;
                lane.ClearSelectionPublic();
                Pump(100);
                Assert.True(notices > 0, "the lane's change should be announced");
                Assert.Empty(vm.SelectedEvents);
                Assert.Null(vm.SelectedNote);
            }
            finally
            {
                vm.PropertyChanged -= count;
            }
        }

        /// <summary>
        /// D562 (his order 2026-12-01, the roll's manipulations the Notation lacked): the roll's
        /// operations reached from another window act on the shared selection as the roll's own
        /// gestures do — a carry onto another voice (a move, or with Ctrl a copy), a note made
        /// as Ctrl+click makes it, the Delete key's menu, and a note's right-click menu.
        /// </summary>
        private static void AssertOperationsFromAnotherSurface(PianoRollView view, PianoRollViewModel vm)
        {
            var comp = vm.Composition!;
            List<ChannelEvent> Events(int m, int ch) => comp.Measures[m].GetChannelBar(ch)!.Events.ToList();
            ZyNote NoteAt(int m, int ch, int beat) => Events(m, ch).OfType<ZyNote>().Single(n => n.StartTime == (ulong)beat * Q);
            System.Windows.Controls.ContextMenu? OpenMenu()
            {
                Pump(150);
                // This thread's windows only: another test's belong to its own thread.
                return System.Windows.PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
                    .Where(s => s.CheckAccess())
                    .Select(s => s.RootVisual).Where(v => v != null)
                    .SelectMany(v => FindVisualChildren<System.Windows.Controls.ContextMenu>(v!))
                    .FirstOrDefault(m => m.IsOpen);
            }
            List<string> Headers(System.Windows.Controls.ContextMenu menu)
                => menu.Items.OfType<System.Windows.Controls.MenuItem>().Select(i => i.Header?.ToString() ?? "").ToList();

            // A move onto the other voice: the note itself goes, same time and pitch; its place
            // on its own voice is filled (D107); the selection is cleared, as after the roll's drag.
            var moving = NoteAt(3, 1, 0);
            int movingPitch = moving.MidiNoteNum;
            vm.SelectEvents(new ChannelEvent[] { moving }, additive: false);
            Assert.True(view.TransferSelectionFromAnotherSurface(new Dictionary<int, int> { [1] = 2 }, copy: false));
            Pump(100);
            Assert.Equal(2, moving.Channel);
            Assert.Equal(movingPitch, moving.MidiNoteNum);
            Assert.Contains(moving, Events(3, 2));
            Assert.DoesNotContain(Events(3, 1).OfType<ZyNote>(), n => n.StartTime == 0);
            Assert.Empty(vm.SelectedEvents);

            // With Ctrl, a copy: the note stays, and one of its pitch stands on the other voice.
            var copied = NoteAt(3, 1, 1);
            vm.SelectEvents(new ChannelEvent[] { copied }, additive: false);
            Assert.True(view.TransferSelectionFromAnotherSurface(new Dictionary<int, int> { [1] = 2 }, copy: true));
            Pump(100);
            Assert.Equal(1, copied.Channel);
            Assert.Contains(copied, Events(3, 1));
            Assert.Contains(Events(3, 2).OfType<ZyNote>(), n => n.StartTime == Q && n.MidiNoteNum == copied.MidiNoteNum && !ReferenceEquals(n, copied));

            // A note made as Ctrl+click makes it: there, on that voice, at that pitch.
            ulong at = comp.Measures[2].StartTime + 2 * Q;
            var made = view.CreateNoteFromAnotherSurface(1, at, 72);
            Assert.NotNull(made);
            Assert.Equal(72, made!.MidiNoteNum);
            Assert.Equal(at, made.AbsoluteStartTime);
            Assert.Contains(made, Events(2, 1));

            // The Delete key: the roll's delete menu; Fill with Rests leaves a rest in its place.
            var deleted = NoteAt(2, 2, 3);
            vm.SelectEvents(new ChannelEvent[] { deleted }, additive: false);
            Assert.True(view.DeleteKeyFromAnotherSurface());
            var deleteMenu = OpenMenu();
            Assert.NotNull(deleteMenu);
            Assert.Equal(new[] { "Fill with Rests", "Fill with Artifacts", "Close the Gap" }, Headers(deleteMenu!));
            deleteMenu!.Items.OfType<System.Windows.Controls.MenuItem>().First()
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
            deleteMenu.IsOpen = false;
            Pump(150);
            Assert.True(!Events(2, 2).Contains(deleted),
                $"status: {vm.StatusText}; bar: {string.Join(" ", Events(2, 2).Select(x => x.GetType().Name + "@" + x.StartTime / Q))}; deleted measure {deleted.MeasureNumber}, owning bar {(deleted.OwningBar == null ? "none" : "set")}");
            Assert.Contains(Events(2, 2).OfType<ZyRest>(), r => r.StartTime == 3 * Q);
            Assert.Empty(vm.SelectedEvents);

            // A note's right-click menu, opened for another window's score.
            view.ShowEventMenuFromAnotherSurface(view, NoteAt(1, 1, 0), null);
            var noteMenu = OpenMenu();
            Assert.NotNull(noteMenu);
            // D141 sixth amendment and D584 (2026-12-15): the mark and Empty the Channel;
            // D587 (2026-12-16): Select All Events in Channel just below the mark.
            Assert.Equal(new[] { "Copy", "Delete Note", "Mark as Set by User", "Select All Events in Channel", "Empty the Channel", "Channel Properties" },
                Headers(noteMenu!));
            noteMenu!.IsOpen = false;
            Pump(100);

            // No tuplet is selected, so none is offered for removal.
            Assert.Null(view.SelectedWholeTupletFromAnotherSurface());

            // D562 first amendment, 9b: the rest the delete left at the end of bar 3 and the note
            // right after it (the one moved there, first in bar 4), selected together: a click on
            // the note makes one note of the two, at the note's pitch, starting where the rest did.
            var rest = Events(2, 2).OfType<ZyRest>().Single(r => r.StartTime == 3 * Q);
            vm.SelectEvents(new ChannelEvent[] { rest, moving }, additive: false);
            Assert.True(view.FuseRestIntoNoteFromAnotherSurface(moving));
            Pump(100);
            Assert.DoesNotContain(Events(2, 2), e => e is ZyRest && e.StartTime == 3 * Q);
            Assert.Contains(Events(2, 2).OfType<ZyNote>(), n => n.StartTime == 3 * Q && n.MidiNoteNum == movingPitch);

            // D562 first amendment, 7b: one note of a chord selected by itself from another
            // window, in the roll too; the roll's follow-up to its move keeps it selected; a
            // selection made in its place clears it.
            var lane = Lane(view);
            var chordBar = comp.Measures[1].GetChannelBar(2)!;
            chordBar.RemoveEvent(NoteAt(1, 2, 2));
            var chord = new ZyChord { StartTime = 2 * Q, AbsoluteStartTime = comp.Measures[1].StartTime + 2 * Q, MetricChronons = Q, Channel = 2 };
            chord.AddNote(new ZyNote { MidiNoteNum = 64, Velocity = 80 });
            chord.AddNote(new ZyNote { MidiNoteNum = 67, Velocity = 80 });
            chordBar.AddEvent(chord, comp);
            lane.RenderContent();
            Pump(100);
            var tone = chord.Notes.Single(n => n.MidiNoteNum == 67);
            Assert.True(view.SelectChordToneFromAnotherSurface(chord, tone));
            Assert.True(lane.HasSelectedChordTone);
            Assert.Same(tone, vm.SelectedChordTone?.Tone);
            Assert.Empty(vm.SelectedEvents);
            tone.MidiNoteNum = 69;
            view.FinishChordToneMoveFromAnotherSurface(chord, tone, 67);
            Assert.Equal(69, tone.MidiNoteNum);
            Assert.Equal(64, chord.Notes.Min(n => n.MidiNoteNum));
            Assert.True(lane.HasSelectedChordTone);
            vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
            Assert.False(lane.HasSelectedChordTone);
            Assert.Null(vm.SelectedChordTone);
        }

        /// <summary>
        /// D566 (his words 2026-12-04: "To place spans in the score, we'll need a demarcated lane
        /// similar to the one for the piano roll."): a Notation on this roll marks the roll's
        /// one edit span from its span lane by the roll's own code — Ctrl+click at each end, an
        /// end taken hold of and dragged as one undo step, the roll's span menu.
        /// </summary>
        private static void AssertNotationSpanLane(PianoRollView roll, PianoRollViewModel vm)
        {
            var span = Zylafaun.Models.Spans.MarkedSpans.EditSpan;
            span.Clear();
            var comp = vm.Composition!;
            var notation = new NotationView { RollSource = () => roll };
            var host = (AlphaTabEngineHost)notation.FindName("NotationHost");
            void Layout() { notation.Measure(new Size(900, 600)); notation.Arrange(new Rect(0, 0, 900, 600)); notation.UpdateLayout(); }
            try
            {
                Layout();
                notation.LoadFromPianoRoll(vm);
                var until = DateTime.Now.AddSeconds(20);
                while (DateTime.Now < until && !(host.Bounds != null && notation.IsDrawn && notation.SpanLanes.Count > 0))
                {
                    Pump(50);
                    Layout();
                }
                Assert.True(notation.SpanLanes.Count > 0, "the Notation should be laid out with its span lanes");
                var lane = notation.SpanLanes[0];
                Assert.True(lane.BarLineXs.Count >= 3, $"the first line should hold four bars ({lane.BarLineXs.Count + 1})");
                double y = (lane.Top + lane.Bottom) / 2;
                ulong BarStart(int k) => comp.Measures[lane.FirstBar + k].StartTime;

                // Ctrl+click on the second bar's line, then on the fourth's: the span from bar 2 to bar 4.
                Assert.True(notation.SpanLanePress(new Point(lane.BarLineXs[0], y), ModifierKeys.Control));
                Assert.Equal(BarStart(1), span.Start);
                Assert.False(span.HasEnd);
                Assert.True(notation.SpanLanePress(new Point(lane.BarLineXs[2], y), ModifierKeys.Control));
                Assert.True(span.IsSet);
                Assert.Equal(BarStart(3), span.End);
                Pump(100);

                // A press beside the end takes hold of it; dragged to the third bar's line and let
                // go, the span ends there, and the drag is one step of the one undo history.
                Assert.True(notation.SpanLanePress(new Point(lane.BarLineXs[2] + 2, y), ModifierKeys.None));
                notation.MoveSpanEndDragTo(new Point(lane.BarLineXs[1], y));
                notation.EndSpanEndDrag();
                Assert.Equal(BarStart(1), span.Start);
                Assert.Equal(BarStart(2), span.End);
                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(BarStart(3), span.End);
                Zylafaun.Services.UndoRedoManager.Instance.Redo();
                Assert.Equal(BarStart(2), span.End);

                // The roll's span menu, opened for the Notation.
                Assert.True(roll.ShowEditSpanMenuFromAnotherSurface(roll));
                Pump(150);
                var menu = System.Windows.PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
                    .Where(s => s.CheckAccess())
                    .Select(s => s.RootVisual).Where(v => v != null)
                    .SelectMany(v => FindVisualChildren<ContextMenu>(v!))
                    .FirstOrDefault(m => m.IsOpen);
                Assert.NotNull(menu);
                var headers = menu!.Items.OfType<MenuItem>().Select(i => i.Header?.ToString() ?? "").ToList();
                // D583 eighth amendment: "Generate this passage again" is the last entry; greyed
                // here, since no agent generated this piece.
                Assert.Equal(new[] { "Clear span", "Channels", "Apply agent", "Generate this passage again" }, headers);
                Assert.False(menu.Items.OfType<MenuItem>().Last().IsEnabled);
                menu.IsOpen = false;
            }
            finally
            {
                span.Clear();
                notation.Shutdown();
                Pump(100);
            }
        }

        /// <summary>
        /// D569 (his order 2026-12-05): the Notation's box selection — ended at the release
        /// without Ctrl, or, with Ctrl held, by letting go of Ctrl after several boxes — opens its
        /// menu (Copy, Move, Transform ▸ Retrograde); Retrograde turns the selection round in time
        /// and Copy and Move put it where a click names, each by the roll, each one undo step.
        /// Bar 1 of the piece is untouched by the checks before this one.
        /// </summary>
        private static void AssertNotationBoxSelection(PianoRollView roll, PianoRollViewModel vm)
        {
            var comp = vm.Composition!;
            var history = Zylafaun.Services.UndoRedoManager.Instance;
            List<ChannelEvent> Events(int m, int ch) => comp.Measures[m].GetChannelBar(ch)!.Events.ToList();
            ZyNote NoteAt(int m, int ch, int beat) => Events(m, ch).OfType<ZyNote>().Single(n => n.StartTime == (ulong)beat * Q);
            int[] Pitches(int ch) => Enumerable.Range(0, 4).Select(b => NoteAt(0, ch, b).MidiNoteNum).ToArray();
            var voice1 = Pitches(1);
            var voice2 = Pitches(2);

            // Retrograde through the roll: the first three crotchets of voice 1, last first; the
            // fourth stands; one undo step puts them back.
            vm.SelectEvents(new ChannelEvent[] { NoteAt(0, 1, 0), NoteAt(0, 1, 1), NoteAt(0, 1, 2) }, additive: false);
            var placed = roll.RetrogradeSelectionFromAnotherSurface(out var refusal);
            Assert.True(placed != null, refusal);
            Pump(100);
            Assert.Equal(new[] { voice1[2], voice1[1], voice1[0], voice1[3] }, Pitches(1));
            Assert.Empty(vm.SelectedEvents);
            history.Undo();
            Pump(100);
            Assert.Equal(voice1, Pitches(1));

            // Copy with a time shift: voice 2's first two crotchets copied two crotchets later.
            vm.SelectEvents(new ChannelEvent[] { NoteAt(0, 2, 0), NoteAt(0, 2, 1) }, additive: false);
            Assert.True(roll.TransferSelectionFromAnotherSurface(new Dictionary<int, int> { [2] = 2 }, copy: true, deltaChronons: 2 * (long)Q));
            Pump(100);
            Assert.Equal(new[] { voice2[0], voice2[1], voice2[0], voice2[1] }, Pitches(2));
            history.Undo();
            Pump(100);
            Assert.Equal(voice2, Pitches(2));

            // Move onto the other voice and a crotchet later: there it stands at its own pitch;
            // its own place has no note left.
            var mover = NoteAt(0, 1, 0);
            vm.SelectEvents(new ChannelEvent[] { mover }, additive: false);
            Assert.True(roll.TransferSelectionFromAnotherSurface(new Dictionary<int, int> { [1] = 2 }, copy: false, deltaChronons: (long)Q));
            Pump(100);
            Assert.Equal(voice1[0], NoteAt(0, 2, 1).MidiNoteNum);
            Assert.DoesNotContain(Events(0, 1).OfType<ZyNote>(), n => n.StartTime == 0);
            history.Undo();
            Pump(100);
            Assert.Equal(voice1, Pitches(1));
            Assert.Equal(voice2, Pitches(2));

            // The Notation on this roll, in a window of its own off screen (a menu opens only over a window).
            var notation = new NotationView { RollSource = () => roll };
            var host = (AlphaTabEngineHost)notation.FindName("NotationHost");
            var notationWindow = new Window
            {
                Content = notation, Width = 900, Height = 600, Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
            };
            notationWindow.Show();
            void Layout() => notationWindow.UpdateLayout();
            void Settle()
            {
                var until = DateTime.Now.AddSeconds(20);
                while (DateTime.Now < until && !(host.Bounds != null && notation.IsDrawn && notation.SpanLanes.Count > 0 && notation.BuildMap != null))
                {
                    Pump(50);
                    Layout();
                }
                Pump(100);
                Layout();
            }
            List<string> Headers(ItemsControl menu) => menu.Items.OfType<MenuItem>().Select(i => i.Header?.ToString() ?? "").ToList();
            try
            {
                Layout();
                notation.LoadFromPianoRoll(vm);
                Settle();
                Assert.True(notation.BuildMap != null && host.Bounds != null, "the Notation should be laid out");
                Rect HeadOf(ChannelEvent e)
                {
                    var drawn = notation.BuildMap!.NotesForEvent(e)[0];
                    var nb = Zylafaun.Services.Notation.NotationClickTarget.EnumerateNoteBounds(host.Bounds!).First(b => ReferenceEquals(b.Note, drawn));
                    var h = nb.NoteHeadBounds;
                    return new Rect(h.X, h.Y, h.W, h.H);
                }
                // A box round two heads, begun well clear of every notehead (the click reaches 24 pixels).
                (Point From, Point To) BoxRound(ChannelEvent a, ChannelEvent b)
                {
                    var ra = HeadOf(a);
                    var rb = HeadOf(b);
                    return (new Point(ra.Left - 30, Math.Min(ra.Top, rb.Top) - 30), new Point(rb.Right + 3, Math.Max(ra.Bottom, rb.Bottom) + 3));
                }
                var n = Enumerable.Range(0, 4).Select(b => NoteAt(0, 1, b)).ToArray();
                PointerPlaceKeysTests.CheckNotation(notation, HeadOf(n[0]));   // D579

                // Without Ctrl: the box selects what it touches, and at the release the menu opens.
                notation.CtrlHeld = () => false;
                var (from, to) = BoxRound(n[0], n[1]);
                Assert.True(notation.BeginPressAt(from, shift: false));
                notation.MoveSelectionPressTo(to);
                notation.EndSelectionPress();
                Pump(100);
                Assert.Contains(n[0], vm.SelectedEvents);
                Assert.Contains(n[1], vm.SelectedEvents);
                Assert.DoesNotContain(n[2], vm.SelectedEvents);
                var menu = notation.BoxSelectionMenu;
                Assert.True(menu != null && menu.IsOpen, "the menu opens when the box is released without Ctrl");
                Assert.Equal(new[] { "Copy", "Move", "Transform" }, Headers(menu!));
                Assert.Equal(new[] { "Retrograde" }, Headers(menu!.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Transform")));
                menu.IsOpen = false;
                Pump(50);

                // With Ctrl: two boxes, the second adding; no menu until Ctrl is let go.
                vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
                notation.CtrlHeld = () => true;
                Assert.True(notation.BeginCtrlBoxPress(from));
                notation.MoveSelectionPressTo(to);
                notation.EndSelectionPress();
                Pump(100);
                Assert.True(notation.IsBoxSelecting);
                Assert.Same(menu, notation.BoxSelectionMenu);
                var (from2, to2) = BoxRound(n[2], n[3]);
                Assert.True(notation.BeginCtrlBoxPress(from2));
                notation.MoveSelectionPressTo(to2);
                notation.EndSelectionPress();
                Pump(100);
                Assert.True(notation.IsBoxSelecting);
                Assert.Same(menu, notation.BoxSelectionMenu);
                Assert.All(n, x => Assert.Contains(x, vm.SelectedEvents));
                notation.CtrlHeld = () => false;
                notation.EndCtrlSelectionByKey();
                Pump(100);
                Assert.False(notation.IsBoxSelecting);
                var menu2 = notation.BoxSelectionMenu;
                Assert.True(menu2 != null && !ReferenceEquals(menu, menu2) && menu2.IsOpen, "letting go of Ctrl opens the menu");
                menu2!.IsOpen = false;
                Pump(50);

                // Transform ▸ Retrograde from the Notation: the bar's four notes, last first.
                Assert.True(notation.RetrogradeSelection());
                Pump(150);
                Assert.Equal(Enumerable.Reverse(voice1).ToArray(), Pitches(1));
                history.Undo();
                Pump(150);
                Assert.Equal(voice1, Pitches(1));
                // The score drawn again from the notes the undo put back.
                var redrawUntil = DateTime.Now.AddSeconds(20);
                while (DateTime.Now < redrawUntil && (notation.BuildMap == null || notation.BuildMap.NotesForEvent(NoteAt(0, 1, 2)).Count == 0))
                {
                    Pump(50);
                    Layout();
                }
                Settle();

                // Copy, then a click on voice 1's staff at bar 1's third crotchet: the first two
                // crotchets are written there, the first two stand.
                n = Enumerable.Range(0, 4).Select(b => NoteAt(0, 1, b)).ToArray();
                vm.SelectEvents(new ChannelEvent[] { n[0], n[1] }, additive: false);
                Pump(100);
                notation.BeginPlacing(copy: true);
                Assert.True(notation.IsPlacing);
                Assert.True(Zylafaun.Services.Notation.NotationCursorGeometry.TryPlace(host.Bounds, notation.BuildMap, 2.0 * Q, out var place));
                var head = HeadOf(n[2]);
                var click = new Point(place.LineX, head.Top + head.Height / 2);
                Assert.True(notation.TryPlacingTarget(click, out int staff, out ulong chronon, out _));
                Assert.Equal(0, staff);
                Assert.Equal(2 * Q, chronon);
                Assert.True(notation.PlaceAt(click));
                Assert.False(notation.IsPlacing);
                Pump(150);
                Assert.Equal(new[] { voice1[0], voice1[1], voice1[0], voice1[1] }, Pitches(1));
                history.Undo();
                Pump(150);
                Assert.Equal(voice1, Pitches(1));
            }
            finally
            {
                vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
                notation.Shutdown();
                notationWindow.Close();
                Pump(100);
            }
        }

        private static SoggettoPhraseRecord LongPhrase(int pitch) => new()
        {
            Phrase = 1, LastPhrase = 1, SoggettoFirstNote = 1, SoggettoNoteCount = 1,
            Notes = { new CantusNoteRecord { Start = 0, Length = 64 * Q, Pitch = pitch } },
        };

        /// <summary>
        /// D508 twelfth amendment: a phrase clicked in the Navigator and the piece never sound
        /// together. Play needs the sound engine, which the tests' folder leaves out: run by hand,
        /// in a copy of that folder with fluidsynth.dll in it, this test alone. No output is on, so
        /// it is silent.
        /// </summary>
        [Fact]
        public void ThePhraseAndThePiece_NeverSoundTogether()
        {
            if (!Zylafaun.Services.Native.FluidsynthNativeBootstrapper.IsAvailable) return;
            RunOnStaThread(() =>
            {
                var view = new PianoRollView();
                var w = OffScreen(view, 1600, 1000);
                try
                {
                    w.Show();
                    var piece = Piece(2);
                    piece.SoundfontOutputEnabled = false;
                    Open(view, piece);
                    var phrase = LongPhrase(57);
                    view.PlayOrStopPhrase(phrase, 0);
                    Assert.True(view.IsPhrasePlaying(phrase));
                    view.Transport_ToggleRunStopChecked();
                    Assert.True(view.IsTransportRunning, ((PianoRollViewModel)view.DataContext).StatusText);
                    Assert.False(view.IsPhrasePlaying(phrase));
                    Pump(200);
                    view.PlayOrStopPhrase(phrase, 0);
                    Assert.False(view.IsTransportRunning);
                    Assert.True(view.IsPhrasePlaying(phrase));
                    view.StopPhrase();
                    Assert.False(view.IsPhrasePlaying(phrase));
                }
                finally { view.StopPhrase(); w.Close(); }
            });
        }

        /// <summary>D508 twelfth amendment: the phrase clicked in the Navigator plays, a second click
        /// ends it, and another takes its place. With no output on, so silently.</summary>
        private static void AssertPhraseTakesTurns(PianoRollView view, PianoRollViewModel vm)
        {
            var comp = vm.Composition!;
            var (one, other) = (LongPhrase(57), LongPhrase(60));
            bool soundfont = comp.SoundfontOutputEnabled;
            comp.SoundfontOutputEnabled = false;
            // D508 thirteenth amendment: the note that sounds is told as it begins, then its end.
            var told = new List<(SoggettoPhraseRecord Phrase, int Note)?>();
            void Tell((SoggettoPhraseRecord Phrase, int Note)? note) => told.Add(note);
            view.PhraseNoteSounding += Tell;
            try
            {
                view.StopPhrase();
                Assert.Empty(told);
                view.PlayOrStopPhrase(one, 0);
                Assert.True(view.IsPhrasePlaying(one));
                view.PlayOrStopPhrase(other, 4 * Q);
                Assert.True(view.IsPhrasePlaying(other) && !view.IsPhrasePlaying(one));
                view.PlayOrStopPhrase(other, 4 * Q);
                Assert.False(view.IsPhrasePlaying(other));
                Assert.Equal(new (SoggettoPhraseRecord, int)?[] { (one, 0), null, (other, 0), null }, told);

                // To its end by itself: each of its notes told, and at the last that none sounds.
                told.Clear();
                var brief = LongPhrase(57);
                (brief.Notes[0].Length, ulong half) = (Q / 2, Q / 2);
                brief.Notes.Add(new CantusNoteRecord { Start = half, Length = half, Pitch = 57 });
                view.PlayOrStopPhrase(brief, 0);
                for (int i = 0; i < 100 && (told.Count == 0 || told[^1] != null); i++) Pump(50);
                Assert.Equal(new (SoggettoPhraseRecord, int)?[] { (brief, 0), (brief, 1), null }, told);

                view.PlayOrStopPhrase(one, 0);
                Assert.True(view.IsPhrasePlaying(one));
                view.StopPhrase();
                Assert.False(view.IsPhrasePlaying(one));
            }
            finally
            {
                view.StopPhrase();
                view.PhraseNoteSounding -= Tell;
                comp.SoundfontOutputEnabled = soundfont;
            }
            Pump(50);
        }

        private static void AssertSharedCursorDrag(PianoRollView view, PianoRollViewModel vm)
        {
            int started = 0, released = 0;
            EventHandler onStart = (_, _) => started++, onRelease = (_, _) => released++;
            view.PlayheadDragStarted += onStart;
            view.PlayheadDragReleased += onRelease;
            // His report 2026-12-15: "Dragging the piano roll cursor no longer plays notes."
            // With NOTHING selected the drag reaches the notes it crosses on every staff; it
            // used to stop at once, finding the channel set's several channels and no one
            // staff to follow. Two staves, so the status line names both notes.
            vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
            view.SeekToTicks(0);
            Pump(50);
            vm.StatusText = "before the drag";
            view.BeginCursorDrag();
            view.DragCursorTo(Q / 2);
            Assert.Equal("Scrub: A3 B3", vm.StatusText);
            Assert.Contains(view.CursorDragSinks!, s => s is Zylafaun.Services.SoundfontPlayer);
            view.EndCursorDrag();
            Assert.Equal("before the drag", vm.StatusText);
            // D585 first amendment, his report 2026-12-23: with Kontakt open and the Soundfont
            // button off, the drag played the program's own voices. (No MIDI port is open in a
            // test, so there is no destination at all.)
            view.SeekToTicks(0);
            Zylafaun.Services.Midi.KontaktPresence.SetReady(true);
            try
            {
                view.BeginCursorDrag();
                view.DragCursorTo(Q / 2);
                Assert.Empty(view.CursorDragSinks!);
                Assert.Equal("Scrub: A3 B3", vm.StatusText);
                view.EndCursorDrag();
                Assert.Null(view.CursorDragSinks);
            }
            finally { Zylafaun.Services.Midi.KontaktPresence.SetReady(false); }
            started = released = 0;
            // D565: the selection and the cursor are independent; a note selected before
            // the drag stays the selection after it, wherever the cursor is let go.
            var selected = vm.Composition!.Measures[0].GetChannelBar(1)!.Events
                .OfType<ZyNote>().First(n => n.AbsoluteStartTime == 0);
            vm.SelectEvents(new ChannelEvent[] { selected }, additive: false);
            Pump(50);
            try
            {
                vm.StatusText = "before the drag";
                view.BeginCursorDrag();
                Assert.Equal(1, started);
                view.DragCursorTo(5 * Q);
                Assert.Equal(5 * Q, vm.CursorChronon);
                view.DragCursorTo(9 * Q);
                Assert.Equal(9 * Q, vm.CursorChronon);
                view.EndCursorDrag();
                Assert.Equal(1, released);
                Assert.Equal(9 * Q, vm.CursorChronon);
                Assert.Equal("before the drag", vm.StatusText);
                // The note under the let-go cursor is found for the Navigator, not selected.
                var near = view.NoteNearestPlayhead();
                Assert.NotNull(near);
                Assert.Equal(9 * Q, near!.AbsoluteStartTime);
                Pump(50);
                Assert.Same(selected, vm.SelectedNote);
                Assert.Equal(new ChannelEvent[] { selected }, vm.SelectedEvents);
                // Released: a further move is no drag.
                view.DragCursorTo(2 * Q);
                Assert.Equal(9 * Q, vm.CursorChronon);
                view.SeekToTicks(0);
                Pump(200);
            }
            finally
            {
                vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
                view.PlayheadDragStarted -= onStart;
                view.PlayheadDragReleased -= onRelease;
            }
        }

        private static void AssertEmptyRollFills(Window w, PianoRollView view, string state)
        {
            var lane = Lane(view);
            var rows = LaneRows(lane);
            Assert.Equal(88, rows.Count);
            var sv = view.TimelineScrollViewer;
            Assert.True(Math.Abs(rows[0].Width - sv.ViewportWidth) < 0.5, $"{state}: rows {rows[0].Width:F1} wide in a window {sv.ViewportWidth:F1} wide");
            var bg = (Canvas)lane.FindName("RowBackgroundCanvas");
            double bottom = bg.TransformToAncestor(sv).Transform(new Point(0, Canvas.GetTop(rows[^1]) + rows[^1].Height)).Y;
            Assert.True(bottom <= sv.ViewportHeight && bottom > sv.ViewportHeight - 30, $"{state}: rows end at {bottom:F1} in a window {sv.ViewportHeight:F1} high");
            Assert.Equal(Visibility.Visible, view.PianoKeysCanvas.Visibility);
            Assert.False(lane.IsHitTestVisible);
            Assert.False(view.KeyPadToggle.IsEnabled);
            AssertKeysBesideRows(w, view, state);
        }
    }

    /// <summary>D562: the tests that run with no other test beside them (see <see cref="PianoRollKeyboardAlignmentTests"/>).</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class PianoRollWindowAloneCollection
    {
        public const string Name = "PianoRollWindowAlone";
    }
}
