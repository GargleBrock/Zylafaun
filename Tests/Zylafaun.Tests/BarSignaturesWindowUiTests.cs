using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-10-24: "I can't see that clicking on a staff in that pop-up does
    /// anything at all." The light dialog starts a window drag on a left press over anything
    /// it does not count as a control, and the drag swallowed the release the staff's click
    /// is read on. These tests open the real windows: every staff lane, and the editor's
    /// measure staff, must count as a control; the editor must open and lay its measure out.
    /// </summary>
    public class BarSignaturesWindowUiTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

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

        private static bool StartsNoWindowDrag(DependencyObject element)
        {
            var method = typeof(DialogLiteWindow).GetMethod("IsInteractiveDescendant", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(method);
            return (bool)method!.Invoke(null, new object[] { element })!;
        }

        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            foreach (int ch in new[] { 1, 2 })
            {
                var bar = comp.Measures[0].GetChannelBar(ch)!;
                for (int b = 0; b < 4; b++)
                    bar.AddEvent(new ZyNote((ulong)b * Q, Q, 60 + 2 * b + ch, channel: ch), comp);
            }
            return comp;
        }

        [Fact]
        public void EveryStaffLane_IsAControl_SoAPressDoesNotDragTheWindow()
        {
            RunOnStaThread(() =>
            {
                var comp = Piece();
                var window = new BarSignaturesWindow();
                try
                {
                    window.ShowMeasure(comp, comp.Measures[0], null);
                    var stack = (System.Windows.Controls.StackPanel)window.FindName("LaneStack");
                    var lanes = stack.Children.OfType<BarSignatureLaneControl>().ToList();
                    Assert.Equal(2, lanes.Count);
                    Assert.All(lanes, lane => Assert.True(StartsNoWindowDrag(lane)));
                }
                finally { window.Close(); }
            });
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint which);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        /// <summary>
        /// D398 eighth amendment (his order 2026-12-27): "should be topmost. It keeps getting lost
        /// behind other windows." Another window of the program brought to the front stays behind
        /// it; a window that waits for an answer stands in front of it until it closes.
        /// </summary>
        [Fact]
        public void TheWindow_StaysInFront_AndGivesWayToAWindowThatWaitsForAnAnswer()
        {
            RunOnStaThread(() =>
            {
                static T Aside<T>(T w, Window? owner) where T : Window
                {
                    w.Owner = owner;
                    w.ShowActivated = false;
                    w.ShowInTaskbar = false;
                    w.WindowStartupLocation = WindowStartupLocation.Manual;
                    (w.Left, w.Top) = (-10000, -10000);
                    return w;
                }
                static IntPtr Handle(Window w) => new System.Windows.Interop.WindowInteropHelper(w).Handle;
                static bool IsInFrontOf(Window front, Window back)
                {
                    for (var h = GetWindow(Handle(front), 2); h != IntPtr.Zero; h = GetWindow(h, 2))   // 2: the next one behind
                        if (h == Handle(back)) return true;
                    return false;
                }
                static void BringForward(Window w) => SetWindowPos(Handle(w), IntPtr.Zero, 0, 0, 0, 0, 0x0013);

                var comp = Piece();
                var main = Aside(new Window { Width = 300, Height = 200 }, null);
                main.Show();
                try
                {
                    var window = Aside(new BarSignaturesWindow(), main);
                    window.ShowMeasure(comp, comp.Measures[1], null);
                    Assert.Equal("Measure 2", window.DialogTitle);
                    window.Show();
                    var other = Aside(new Window { Width = 300, Height = 200 }, main);
                    other.Show();
                    BringForward(other);
                    Assert.True(IsInFrontOf(window, other), "another window brought forward stays behind");

                    var asking = Aside(new Window { Width = 300, Height = 200 }, main);
                    window.WindowWaitingForAnAnswer = () => Handle(asking);
                    bool? gaveWay = null;
                    asking.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        gaveWay = IsInFrontOf(asking, window);
                        asking.Close();
                    }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    asking.ShowDialog();
                    Assert.True(gaveWay, "a window that waits for an answer is not covered");

                    BringForward(other);
                    Assert.True(window.Topmost);
                    Assert.True(IsInFrontOf(window, other), "in front again once it is answered");

                    // An ordinary window does get covered, so the checks above mean something.
                    window.Topmost = false;
                    BringForward(other);
                    Assert.False(IsInFrontOf(window, other));
                }
                finally { main.Close(); }
            });
        }

        /// <summary>
        /// D398 sixth amendment (his order 2026-11-28): "The staff lines extend out further to
        /// the right than needed, so reduce their width, and then, to the right of them, place
        /// the name of that channel when present." Every lane's lines end where the longest
        /// lane's signatures end; the name stands right of them in one column; a lane with no
        /// name ends just after its lines; the lines no longer stretch to a wider lane.
        /// </summary>
        [Fact]
        public void TheStaffLinesEndAtTheSignatures_AndTheChannelNameStandsRightOfThem()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);
                Assert.True(comp.RenameChannel(1, "Soprano"));
                Assert.True(comp.RenameChannel(2, "  "));
                Assert.True(comp.RenameChannel(3, "String Ensemble 1 (2)"));
                var window = new BarSignaturesWindow();
                try
                {
                    window.ShowMeasure(comp, comp.Measures[0], new[] { 1, 2, 3 });
                    var stack = (System.Windows.Controls.StackPanel)window.FindName("LaneStack");
                    var lanes = stack.Children.OfType<BarSignatureLaneControl>().ToList();
                    Assert.Equal(3, lanes.Count);

                    // One staff length for every lane: the longest lane's signatures.
                    double longest = Services.Notation.BarSignatures.Build(comp, comp.Measures[0], new[] { 1, 2, 3 })
                        .Max(l => BarSignatureLaneControl.RequiredStaffWidth(l, BarSignatureLaneControl.DefaultSpace));
                    Assert.All(lanes, l => Assert.Equal(longest, l.StaffWidth));
                    double staffRight = lanes[0].StaffRightPx;
                    Assert.All(lanes, l => Assert.Equal(staffRight, l.StaffRightPx, 6));
                    Assert.All(lanes, l => Assert.Equal(staffRight + 7.0, l.NameLeftPx, 6));

                    // Each lane as wide as its own name needs; the blank name counts as none.
                    foreach (var l in lanes) l.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Assert.Equal("Soprano", BarSignatureLaneControl.NameOf(lanes[0].Lane!));
                    Assert.Equal("", BarSignatureLaneControl.NameOf(lanes[1].Lane!));
                    // Layout rounds a size to the screen's device pixels (at 225%, steps of 1/2.25).
                    Assert.InRange(lanes[1].DesiredSize.Width - Math.Ceiling(staffRight + 9.0), -0.5, 0.5);
                    Assert.InRange(lanes[0].DesiredSize.Width
                        - Math.Ceiling(lanes[0].NameLeftPx + BarSignatureLaneControl.NameTextWidth("Soprano") + 9.0), -0.5, 0.5);
                    Assert.True(lanes[2].DesiredSize.Width > lanes[0].DesiredSize.Width);

                    // Drawn in a lane wider than it needs, the lines still end at the signatures:
                    // nothing drawn between the lines' end and the name, nor past a missing name.
                    var blank = lanes[1];
                    blank.Arrange(new Rect(0, 0, staffRight + 80, blank.DesiredSize.Height));
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        (int)Math.Ceiling(staffRight + 80), (int)Math.Ceiling(blank.DesiredSize.Height), 96, 96,
                        System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(blank);
                    int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
                    var pixels = new byte[width * height * 4];
                    bitmap.CopyPixels(pixels, width * 4, 0);
                    bool AnyInk(int x0, int x1)
                    {
                        for (int y = 0; y < height; y++)
                            for (int x = x0; x < x1; x++)
                                if (pixels[(y * width + x) * 4 + 3] != 0) return true;
                        return false;
                    }
                    Assert.True(AnyInk((int)staffRight - 3, (int)staffRight - 1));   // the lines reach their end
                    Assert.False(AnyInk((int)Math.Ceiling(staffRight) + 1, width));   // and stop there
                }
                finally { window.Close(); }
            });
        }

        /// <summary>
        /// D398 seventh amendment (his order 2026-11-28): "when the mouse pointer is over a
        /// channel in that list, its name should highlight ... name and staff should highlight
        /// in our highlight color to indicate that it is clickable." Lit, the lane draws its
        /// staff lines and its name in ZySplitBorderHighlight; unlit, nothing of that colour.
        /// </summary>
        [Fact]
        public void UnderThePointer_TheStaffLinesAndTheNameTakeTheHighlightColour()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                Assert.True(comp.RenameChannel(1, "Soprano"));
                var lane = new BarSignatureLaneControl
                {
                    Lane = Services.Notation.BarSignatures.Build(comp, comp.Measures[0], new[] { 1 }).Single()
                };
                lane.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                lane.Arrange(new Rect(lane.DesiredSize));

                int Lit()
                {
                    int w = (int)Math.Ceiling(lane.ActualWidth), h = (int)Math.Ceiling(lane.ActualHeight);
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96,
                        System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(lane);
                    var px = new byte[w * h * 4];
                    bitmap.CopyPixels(px, w * 4, 0);
                    int count = 0, nameCount = 0;
                    for (int i = 0; i < w * h; i++)
                    {
                        // Pbgra32: blue, green, red, alpha; the house highlight is #02D1D4.
                        if (px[i * 4 + 3] == 255 && px[i * 4] == 0xD4 && px[i * 4 + 1] == 0xD1 && px[i * 4 + 2] == 0x02)
                        {
                            count++;
                            if (i % w >= lane.NameLeftPx) nameCount++;
                        }
                    }
                    Assert.True(count == 0 || nameCount > 0, "the name lights with the lines");
                    return count;
                }

                Assert.False(lane.IsHighlighted);
                Assert.Equal(0, Lit());
                lane.SetHighlighted(true);
                lane.UpdateLayout();   // the redraw the screen would make
                Assert.True(Lit() > 5 * 20);   // five lines, each well over twenty pixels long
                lane.SetHighlighted(false);
                lane.UpdateLayout();
                Assert.Equal(0, Lit());
            });
        }

        [Fact]
        public void TheEditor_Opens_WithTheHouseControls_AndItsMeasureStaffIsAControl()
        {
            RunOnStaThread(() =>
            {
                var comp = Piece();
                var lane = Services.Notation.BarSignatures.Build(comp, comp.Measures[0]).First();
                var library = new[]
                {
                    new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard"),
                    new ZyMeter(new TimeSignature(5, 4), label: "5-4_2plus3"),
                };
                var dialog = new BarSignatureEditDialog(lane, comp, comp.Measures[0], library);
                try
                {
                    Assert.Equal("Signatures: Measure 1, Channel 1", dialog.DialogTitle);   // D398 ninth amendment

                    // The meter drop list: the measure's 4/4 and the library's two, the 4/4 picked.
                    var meters = (DropList)dialog.FindName("MeterList");
                    var names = meters.Items.Cast<object>().Select(o => o.ToString()).ToArray();
                    Assert.Equal(new[] { "3/4", "4/4", "5/4 (2+3)" }, names);
                    Assert.Equal("4/4", meters.SelectedItem?.ToString());

                    // The key: three joined drop lists.
                    Assert.IsType<LeftEndDropList>(dialog.FindName("LetterList"));
                    Assert.IsType<CenterDropList>(dialog.FindName("AccidentalList"));
                    Assert.IsType<RightEndDropList>(dialog.FindName("ModeList"));
                    Assert.Equal(7, ((DropList)dialog.FindName("LetterList")).Items.Count);
                    Assert.Equal(3, ((DropList)dialog.FindName("AccidentalList")).Items.Count);
                    // D399 fourth amendment: Major, Minor and the six modes drawn as letters,
                    // each authentic and plagal, as the Sketch's Key list names them.
                    Assert.Equal(
                        new[]
                        {
                            "Major", "Minor", "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian",
                            "Mixolydian", "Hypomixolydian", "Ionian", "Hypoionian", "Aeolian", "Hypoaeolian",
                        },
                        ((DropList)dialog.FindName("ModeList")).Items.Cast<object>().Select(o => o.ToString()).ToArray());

                    // The measure staff, for the click before a note: a control, its notes laid out.
                    var staff = (VoiceStaffControl)dialog.FindName("MeasureStaff");
                    Assert.True(StartsNoWindowDrag(staff));
                    staff.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    staff.Arrange(new Rect(staff.DesiredSize));
                    Assert.Equal(4, staff.Records.Count(r => !r.IsRest));
                }
                finally { dialog.Close(); }
            });
        }

        /// <summary>
        /// D399 third amendment (his order 2026-10-26): Start and End show where the meter in
        /// this measure begins and ends; picking another meter puts Start at this measure and End
        /// by the switch; what is typed there is the span written. The accidental list's first
        /// entry is the natural sign.
        /// </summary>
        [Fact]
        public void TheEditor_StartAndEnd_FollowTheMeterAndTheSwitch_AndTypedNumbersAreWritten()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 6);
                var threeFour = new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard");
                Assert.NotNull(comp.ChangeMeter(3, 5, threeFour));
                var measure = comp.Measures[3];   // measure 4, inside the 3/4 run 3–5
                var lane = Services.Notation.BarSignatures.Build(comp, measure).First();
                var library = new[] { threeFour, new ZyMeter(new TimeSignature(4, 4), label: "4-4_Standard") };
                var dialog = new BarSignatureEditDialog(lane, comp, measure, library);
                try
                {
                    var start = (System.Windows.Controls.TextBox)dialog.FindName("StartBox");
                    var end = (System.Windows.Controls.TextBox)dialog.FindName("EndBox");
                    Assert.Equal(("3", "5"), (start.Text, end.Text));
                    Assert.Equal("♮", ((DropList)dialog.FindName("AccidentalList")).Items[0]?.ToString());

                    var meters = (DropList)dialog.FindName("MeterList");
                    meters.SelectedItem = meters.Items.Cast<object>().First(o => o.ToString() == "4/4");
                    Assert.Equal(("4", "5"), (start.Text, end.Text));

                    var toggle = (System.Windows.Controls.Button)dialog.FindName("ScopeToggle");
                    toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Assert.Equal(("4", "4"), (start.Text, end.Text));

                    end.Text = "6";
                    typeof(BarSignatureEditDialog).GetMethod("Accept", BindingFlags.NonPublic | BindingFlags.Instance)!
                        .Invoke(dialog, null);
                    Assert.NotNull(dialog.Result);
                    Assert.Equal("4/4", Services.Notation.BarSignatureEditor.MeterDisplay(dialog.Result!.Meter!));
                    Assert.Equal((4, 6), (dialog.Result.MeterFirst, dialog.Result.MeterLast));
                }
                finally { dialog.Close(); }
            });
        }

        /// <summary>
        /// His report 2026-12-12: "The 'this staff' toggle button does nothing. Changes are
        /// applied to every staff". By his rule of 2026-11-22 a mode goes on every staff, and so
        /// does any key where the staves stand in a mode (D408 seventh amendment); the switch
        /// then reads All staves and is not to be changed. For a tonal key in a tonal piece it
        /// is his to set, and This staff writes that staff alone.
        /// </summary>
        [Fact]
        public void TheStavesSwitch_ReadsAllStaves_AndIsFixed_WhereTheRulePutsTheKeyOnEveryStaff()
        {
            RunOnStaThread(() =>
            {
                var comp = Piece();
                var lane = Services.Notation.BarSignatures.Build(comp, comp.Measures[0]).First();
                var dialog = new BarSignatureEditDialog(lane, comp, comp.Measures[0], Array.Empty<ZyMeter>());
                try
                {
                    var toggle = (System.Windows.Controls.Button)dialog.FindName("StavesToggle");
                    var modes = (DropList)dialog.FindName("ModeList");
                    void Pick(string name) => modes.SelectedItem = modes.Items.Cast<object>().First(o => o.ToString() == name);

                    // A tonal piece, a tonal key: his to set.
                    Assert.True(toggle.IsEnabled);
                    Assert.Equal("This staff", toggle.Content);

                    // A mode picked: all staves, fixed.
                    Pick("Dorian");
                    Assert.True(dialog.KeyGoesOnEveryStaffByRule);
                    Assert.False(toggle.IsEnabled);
                    Assert.Equal("All staves", toggle.Content);
                    Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(toggle));

                    // Major again: his to set once more, where he left it.
                    Pick("Major");
                    Assert.True(toggle.IsEnabled);
                    Assert.Equal("This staff", toggle.Content);
                    Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(toggle));
                }
                finally { dialog.Close(); }

                // The other staff stands in a mode: any key written here goes on every staff.
                var modal = Piece();
                Services.Notation.BarSignatureEditor.Apply(modal, 2, 1,
                    new Services.Notation.BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), null));
                var modalLane = Services.Notation.BarSignatures.Build(modal, modal.Measures[0]).First();
                var second = new BarSignatureEditDialog(modalLane, modal, modal.Measures[0], Array.Empty<ZyMeter>());
                try
                {
                    var toggle = (System.Windows.Controls.Button)second.FindName("StavesToggle");
                    var modes = (DropList)second.FindName("ModeList");
                    Assert.Equal("Dorian", modes.SelectedItem?.ToString());
                    Assert.False(toggle.IsEnabled);
                    Assert.Equal("All staves", toggle.Content);
                    modes.SelectedItem = modes.Items.Cast<object>().First(o => o.ToString() == "Major");
                    Assert.False(toggle.IsEnabled);   // the other staff still stands in the mode
                    Assert.Equal("All staves", toggle.Content);
                }
                finally { second.Close(); }

                // A tonal key on This staff in a tonal piece is written on that staff alone.
                var tonal = Piece();
                Services.Notation.BarSignatureEditor.Apply(tonal, 1, 1,
                    new Services.Notation.BarSignatureEdit(null, true, new KeySignature(7, "Major"), null));
                Assert.NotNull(tonal.ChannelKeySignatureAt(1, 0));
                Assert.Null(tonal.ChannelKeySignatureAt(2, 0));
            });
        }

        /// <summary>
        /// D399 tenth amendment (his order 2026-12-14): the editor "needs OK/Cancel buttons at
        /// the bottom." OK writes as the green check does, Cancel nothing as the red X does;
        /// neither answers a bare Enter.
        /// </summary>
        [Fact]
        public void TheEditor_HasOkAndCancelAtItsFoot_OkWrites_CancelWritesNothing()
        {
            RunOnStaThread(() =>
            {
                var comp = Piece();
                var lane = Services.Notation.BarSignatures.Build(comp, comp.Measures[0]).First();
                BarSignatureEditDialog Open()
                {
                    var dialog = new BarSignatureEditDialog(lane, comp, comp.Measures[0], Array.Empty<ZyMeter>())
                    {
                        Left = -10000, Top = -10000, ShowActivated = false,
                        WindowStartupLocation = WindowStartupLocation.Manual,
                    };
                    dialog.Show();
                    var letters = (DropList)dialog.FindName("LetterList");
                    letters.SelectedItem = letters.Items.Cast<object>().First(o => o.ToString() == "G");
                    return dialog;
                }

                var dialog = Open();
                try
                {
                    var ok = (System.Windows.Controls.Button)dialog.FindName("OkButton");
                    var cancel = (System.Windows.Controls.Button)dialog.FindName("CancelButton");
                    Assert.Equal(("OK", "Cancel"), (ok.Content, cancel.Content));
                    Assert.False(ok.IsDefault);

                    // Side by side, OK first, in a lane under everything else in the window. The lane
                    // (eleventh amendment) reaches from side to side with a background of its own,
                    // and the pair stands at its right end.
                    var row = (System.Windows.Controls.Panel)ok.Parent;
                    Assert.Same(row, cancel.Parent);
                    Assert.Equal(row.Children.IndexOf(ok) + 1, row.Children.IndexOf(cancel));
                    var buttonLane = (System.Windows.Controls.Border)row.Parent;
                    var body = (System.Windows.Controls.Panel)buttonLane.Parent;
                    Assert.Same(buttonLane, body.Children[body.Children.Count - 1]);
                    dialog.UpdateLayout();
                    Assert.Equal(body.ActualWidth, buttonLane.ActualWidth, 3);
                    Assert.InRange(dialog.ActualWidth - buttonLane.ActualWidth, 0, 3);
                    double cancelRight = cancel.TranslatePoint(new Point(cancel.ActualWidth, 0), buttonLane).X;
                    Assert.InRange(buttonLane.ActualWidth - cancelRight, 7, 9);
                    System.Windows.Media.Color Of(System.Windows.Media.Brush brush) => ((System.Windows.Media.SolidColorBrush)brush).Color;
                    Assert.Equal(3, new[] { Of(buttonLane.Background), Of(ok.Background), Of(dialog.ContentBackground) }.Distinct().Count());

                    ok.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Assert.False(dialog.IsVisible);
                    Assert.Equal(new KeySignature(7, "Major"), dialog.Result!.Key);
                }
                finally { dialog.Close(); }

                dialog = Open();
                try
                {
                    var cancel = (System.Windows.Controls.Button)dialog.FindName("CancelButton");
                    ((System.Windows.Input.RoutedCommand)cancel.Command).Execute(null, cancel);
                    Assert.False(dialog.IsVisible);
                    Assert.Null(dialog.Result);
                }
                finally { dialog.Close(); }
            });
        }

        /// <summary>
        /// D399 eleventh amendment (his order 2026-12-14): "The key lane needs the same toggle,
        /// start and end fields, and labels as the meter lane." They show where the key here begins
        /// and ends, follow the key picked and the switch, and keep what is typed, as the meter's do.
        /// </summary>
        [Fact]
        public void TheKeyLane_HasTheMetersSwitch_StartAndEnd_AndWhatIsTypedIsWritten()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8);
                foreach (var (at, key) in new[] { (3, new KeySignature(7, "Major")), (7, new KeySignature(5, "Major")) })
                    MarkerPlacement.PlaceMarker(comp.Measures, comp.Measures[at - 1].StartTime, new ZyKeySignature(key, 0, 1), 1);
                var measure = comp.Measures[4];   // measure 5, inside the G major run 3 to 6
                BarSignatureEditDialog Open(int channel = 1) => new(
                    Services.Notation.BarSignatures.Build(comp, measure).Single(l => l.ChannelIndex == channel),
                    comp, measure, Array.Empty<ZyMeter>())
                {
                    Left = -10000, Top = -10000, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                };
                T Named<T>(BarSignatureEditDialog d, string name) => (T)d.FindName(name);
                (string, string) Boxes(BarSignatureEditDialog d)
                    => (Named<System.Windows.Controls.TextBox>(d, "KeyStartBox").Text, Named<System.Windows.Controls.TextBox>(d, "KeyEndBox").Text);
                void Click(BarSignatureEditDialog d, string name) => Named<System.Windows.Controls.Button>(d, name)
                    .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                void Pick(BarSignatureEditDialog d, string list, string entry)
                    => Named<DropList>(d, list).SelectedItem = Named<DropList>(d, list).Items.Cast<object>().First(o => o.ToString() == entry);

                var dialog = Open();
                try
                {
                    dialog.Show();
                    // The same controls, each standing under the meter's.
                    foreach (var (key, meter) in new[] { ("KeyScopeToggle", "ScopeToggle"), ("KeyStartBox", "StartBox"), ("KeyEndBox", "EndBox") })
                    {
                        var (k, m) = (Named<FrameworkElement>(dialog, key), Named<FrameworkElement>(dialog, meter));
                        Assert.Equal((m.ActualWidth, m.ActualHeight), (k.ActualWidth, k.ActualHeight));
                        Assert.Equal(m.TranslatePoint(default, dialog).X, k.TranslatePoint(default, dialog).X, 3);
                        Assert.True(k.TranslatePoint(default, dialog).Y > m.TranslatePoint(default, dialog).Y);
                    }
                    Assert.Equal("To the next change", Named<System.Windows.Controls.Button>(dialog, "KeyScopeToggle").Content);
                    var keySpan = Named<System.Windows.Controls.Panel>(dialog, "KeySpan");
                    Assert.Equal(new[] { "Start", "End" }, keySpan.Children.OfType<System.Windows.Controls.TextBlock>().Select(t => t.Text));

                    Assert.Equal(("3", "6"), Boxes(dialog));
                    Pick(dialog, "LetterList", "D");
                    Assert.Equal(("5", "6"), Boxes(dialog));
                    Click(dialog, "KeyScopeToggle");
                    Assert.Equal("This measure only", Named<System.Windows.Controls.Button>(dialog, "KeyScopeToggle").Content);
                    Assert.Equal(("5", "5"), Boxes(dialog));
                    Assert.Equal(("1", "8"), (Named<System.Windows.Controls.TextBox>(dialog, "StartBox").Text,
                        Named<System.Windows.Controls.TextBox>(dialog, "EndBox").Text));   // the meter's are its own

                    Named<System.Windows.Controls.TextBox>(dialog, "KeyStartBox").Text = "4";
                    Named<System.Windows.Controls.TextBox>(dialog, "KeyEndBox").Text = "7";
                    Pick(dialog, "LetterList", "A");
                    Assert.Equal(("4", "7"), Boxes(dialog));                               // typed: kept
                    Click(dialog, "OkButton");
                    Assert.Equal((4, 7), (dialog.Result!.KeyFirst, dialog.Result.KeyLast));
                    Assert.Null(dialog.Result.Meter);
                }
                finally { dialog.Close(); }

                // To the next change: no measures are named, and the key stands to each staff's next change.
                dialog = Open();
                try
                {
                    dialog.Show();
                    Pick(dialog, "LetterList", "D");
                    Click(dialog, "OkButton");
                    Assert.Equal(new KeySignature(2, "Major"), dialog.Result!.Key);
                    Assert.Null(dialog.Result.KeyFirst);
                    Assert.Null(dialog.Result.KeyLast);
                }
                finally { dialog.Close(); }

                // A later End typed, the key unchanged: that key carried on. Nothing touched: nothing written.
                foreach (bool typed in new[] { true, false })
                {
                    dialog = Open();
                    try
                    {
                        dialog.Show();
                        if (typed) Named<System.Windows.Controls.TextBox>(dialog, "KeyEndBox").Text = "8";
                        Click(dialog, "OkButton");
                        Assert.Equal(typed ? new KeySignature(7, "Major") : (KeySignature?)null, dialog.Result!.Key);
                        if (typed) Assert.Equal((3, 8), (dialog.Result.KeyFirst, dialog.Result.KeyLast));
                        else Assert.True(dialog.Result.IsEmpty);
                    }
                    finally { dialog.Close(); }
                }

                // Before the clicked note: the key begins in this measure, and Start is not to be changed.
                dialog = Open();
                try
                {
                    dialog.Show();
                    Named<System.Windows.Controls.TextBox>(dialog, "KeyStartBox").Text = "2";
                    Click(dialog, "AtToggle");
                    Assert.Equal(("5", "6"), Boxes(dialog));
                    Assert.False(Named<System.Windows.Controls.TextBox>(dialog, "KeyStartBox").IsEnabled);
                    Click(dialog, "AtToggle");
                    Assert.True(Named<System.Windows.Controls.TextBox>(dialog, "KeyStartBox").IsEnabled);
                }
                finally { dialog.Close(); }
            });
        }

        [Fact]
        public void ChangeMeter_FromStartToEnd_WritesThoseMeasuresOnly_AndUndoes()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 6);
            var threeFour = new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard");

            var change = comp.ChangeMeter(2, 4, threeFour);
            Assert.NotNull(change);
            Assert.Equal((2, 4), (change!.FirstMeasureNumber, change.LastMeasureNumber));
            Assert.Equal((2, 4), comp.MeterRunAround(3));
            Assert.Equal((5, 6), comp.MeterRunAround(6));
            Assert.Equal(3 * Q, comp.Measures[1].Duration);
            Assert.Equal(4 * Q, comp.Measures[4].Duration);
            Assert.Null(comp.ChangeMeter(2, 4, threeFour));   // already there
            Assert.Null(comp.ChangeMeter(5, 9, threeFour));   // past the piece's end

            comp.UndoMeterChange(change);
            Assert.Equal((1, 6), comp.MeterRunAround(3));
            Assert.Equal(4 * Q, comp.Measures[1].Duration);
        }
    }
}
