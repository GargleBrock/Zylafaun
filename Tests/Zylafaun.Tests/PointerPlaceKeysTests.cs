using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D579 (his words 2026-12-13): the crosshair of the piano roll and of the Notation, lit while
/// Ctrl is held where a Ctrl+click writes a note, and Space answered by what is under the
/// pointer. A test cannot move the pointer or press a key: what is under it is handed in, and
/// the keys themselves are his check (LOOSE_ENDS 0pr91).
/// </summary>
public class PointerPlaceKeysTests
{
    private static Color At(BitmapSource picture, int x, int y)
    {
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }

    [Fact]
    public void TheLitCrosshairIsTealDownAndRedAcross()
    {
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var teal = (Color)Application.Current.Resources["ZySplitBorderHighlightColor"];
            Assert.Equal(Color.FromRgb(0x02, 0xD1, 0xD4), teal);
            foreach (int size in new[] { 32, 64, 96 })
            {
                var picture = CrosshairCursors.Draw(teal, CrosshairCursors.CreateRed, Colors.Black, size);
                int c = size / 2, arm = (int)Math.Round(size * 0.3125);
                Assert.Equal(teal, At(picture, c, c - arm + 1));
                Assert.Equal(teal, At(picture, c, c + arm - 2));
                Assert.Equal(CrosshairCursors.CreateRed, At(picture, c - arm + 1, c));
                Assert.Equal(CrosshairCursors.CreateRed, At(picture, c + arm - 2, c));
                Assert.Equal(Colors.Black, At(picture, c, c - arm - 1));   // the edge round it
                Assert.Equal(0, At(picture, 1, 1).A);
            }

            // Windows takes both pictures as pointers (a picture refused falls back to the plain cross).
            var on = new Border();
            Assert.NotSame(Cursors.Cross, CrosshairCursors.CreateNote(on));
            Assert.NotSame(Cursors.Cross, CrosshairCursors.OnLightGround(on));
            Assert.Same(CrosshairCursors.CreateNote(on), CrosshairCursors.CreateNote(on));
            Assert.NotSame(CrosshairCursors.CreateNote(on), CrosshairCursors.OnLightGround(on));
        });
    }

    [Fact]
    public void SpaceStaysWithAnotherWindowOnlyWhereTextIsTypedOrAnAnswerIsWaitedFor()
    {
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var main = new Window();
            var other = new Window();
            // The music's own window: never, a text box included (D498).
            Assert.False(PointerPlaceKeys.KeepsItsSpace(main, main, new TextBox(), modal: false));
            // Another window: a button there does not keep it, a text box does.
            Assert.False(PointerPlaceKeys.KeepsItsSpace(other, main, new Button(), modal: false));
            Assert.False(PointerPlaceKeys.KeepsItsSpace(other, main, null, modal: false));
            Assert.True(PointerPlaceKeys.KeepsItsSpace(other, main, new TextBox(), modal: false));
            Assert.True(PointerPlaceKeys.KeepsItsSpace(other, main, new PasswordBox(), modal: false));
            Assert.True(PointerPlaceKeys.KeepsItsSpace(other, main, new ComboBox { IsEditable = true }, modal: false));
            // A window that must be answered first keeps it whatever has the keyboard.
            Assert.True(PointerPlaceKeys.KeepsItsSpace(other, main, new Button(), modal: true));
        });
    }

    /// <summary>
    /// D579 first amendment: the pointer brought over the music takes the keyboard back from
    /// another program once it has been moved there and has come to rest. Taking it is his check:
    /// a test takes the keyboard from nobody.
    /// </summary>
    [Fact]
    public void ThePointerTakesTheKeyboardOnlyWhenMovedThereAndAtRest()
    {
        var lostAt = new Point(5000, 900);
        Assert.False(PointerTakesKeyboard.HasMoved(lostAt, lostAt));                     // the roll scrolls under a pointer that stands still
        Assert.False(PointerTakesKeyboard.HasMoved(lostAt, new Point(5010, 910)));       // the mouse was nudged
        Assert.True(PointerTakesKeyboard.HasMoved(lostAt, new Point(1200, 900)));

        var over = new Point(1200, 900);
        Assert.True(PointerTakesKeyboard.HasComeToRest(over, over, buttonDown: false));
        Assert.True(PointerTakesKeyboard.HasComeToRest(over, new Point(1212, 895), buttonDown: false));   // a hand is never quite still
        Assert.False(PointerTakesKeyboard.HasComeToRest(over, new Point(1300, 900), buttonDown: false));  // on its way elsewhere
        Assert.False(PointerTakesKeyboard.HasComeToRest(over, over, buttonDown: true));                   // something is being dragged
    }

    /// <summary>
    /// D579 second amendment: the keyboard goes back to the window it was taken from once the
    /// pointer is over that window again, and to no other.
    /// </summary>
    [Fact]
    public void TheKeyboardGoesBackWhenThePointerIsOverTheWindowItWasTakenFrom()
    {
        IntPtr other = 11, lanes = 22, dialog = 33, third = 44;
        PointerTakesKeyboard.ReturnStep Step(IntPtr hasKeyboard, IntPtr underPointer, bool buttonDown = false)
            => PointerTakesKeyboard.NextReturnStep(other, lanes, hasKeyboard, underPointer, buttonDown);

        Assert.Equal(PointerTakesKeyboard.ReturnStep.Wait, Step(lanes, lanes));
        Assert.Equal(PointerTakesKeyboard.ReturnStep.GiveBack, Step(lanes, other));
        Assert.Equal(PointerTakesKeyboard.ReturnStep.Wait, Step(lanes, third));                    // a program he was not in
        Assert.Equal(PointerTakesKeyboard.ReturnStep.Wait, Step(lanes, other, buttonDown: true));  // a note dragged over the window's edge
        Assert.Equal(PointerTakesKeyboard.ReturnStep.Wait, Step(IntPtr.Zero, other));              // Windows is between two windows
        Assert.Equal(PointerTakesKeyboard.ReturnStep.Forget, Step(dialog, other));                 // a dialog opened: what is typed is for it
        Assert.Equal(PointerTakesKeyboard.ReturnStep.Forget, Step(third, lanes));                  // he went to a third program
    }

    /// <summary>
    /// His check 4 of 2026-12-14: after a click on the transport, Space over the lanes did
    /// nothing. The transport is made the active window here and sent a real Space by Windows,
    /// on a desktop of the test's own that is never shown, so no window covers his and the
    /// keyboard is taken from nobody.
    /// </summary>
    [Fact]
    public void AKeyIsHeardWhileTheTransportIsTheActiveWindow()
    {
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var desktop = CreateDesktopW("ZylafaunKeyTest", IntPtr.Zero, IntPtr.Zero, 0, AllAccess, IntPtr.Zero);
            Assert.True(desktop != IntPtr.Zero && SetThreadDesktop(desktop), "the test should have a desktop of its own");
            var main = new Window { Width = 600, Height = 300 };
            try
            {
                main.Show();
                var transport = new TransportDialogLite { Owner = main };
                var heard = Key.None;
                transport.PreviewKeyDown += (_, e) => heard = e.Key;
                transport.Show();
                transport.Activate();
                Settle();
                var handle = new WindowInteropHelper(transport).Handle;
                Assert.Equal(handle, GetActiveWindow());
                PostMessageW(handle, KeyDownMessage, (IntPtr)0x20, (IntPtr)0x00390001);
                Settle();
                Assert.Equal(Key.Space, heard);
            }
            finally
            {
                main.Close();   // the transport goes with it
                TransportDialogLite.ForgetPlaceOfThisRun();
            }
        });
    }

    private static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private const uint AllAccess = 0x10000000, KeyDownMessage = 0x0100;   // GENERIC_ALL, WM_KEYDOWN

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll")] private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hwnd, uint message, IntPtr w, IntPtr l);

    /// <summary>The roll's part, run in the one off-screen view of <see cref="PianoRollKeyboardAlignmentTests"/>.</summary>
    internal static void CheckRoll(PianoRollView view, NoteChannelLane lane)
    {
        var held = lane.CtrlHeld;
        try
        {
            lane.CtrlHeld = () => false;
            Assert.Same(Cursors.Cross, lane.GridPointer());
            lane.CtrlHeld = () => true;
            Assert.Same(CrosshairCursors.CreateNote(lane), lane.GridPointer());
            // Over a rest or an artifact the lit crosshair covers their own pointer; over a note not.
            lane.ShowGridPointerOver(new ZyRest());
            Assert.True(lane.ForceCursor);
            lane.ShowGridPointerOver(new ZyNote());
            Assert.False(lane.ForceCursor);
            lane.CtrlHeld = () => false;
            lane.ShowGridPointerOver(new ZyRest());
            Assert.False(lane.ForceCursor);
            Assert.Same(Cursors.Cross, lane.Cursor);
        }
        finally { lane.CtrlHeld = held; lane.Cursor = null; }

        // Space: over the lanes the roll's, over the keyboard and the toolbar's lists not.
        Assert.Same(view, PointerPlaceKeys.PlayerAt(lane));
        Assert.Same(view, PointerPlaceKeys.PlayerAt(lane.NotesCanvas));
        Assert.Null(PointerPlaceKeys.PlayerAt(view.KeyboardBorder));
        Assert.Null(PointerPlaceKeys.PlayerAt(view.ModeSelector));
        Assert.Null(PointerPlaceKeys.PlayerAt(null));
    }

    /// <summary>The Notation's part, over a score that is laid out; <paramref name="head"/> is a notehead's place.</summary>
    internal static void CheckNotation(NotationView notation, Rect head)
    {
        var ground = (FrameworkElement)notation.FindName("NotationGround");
        var plain = CrosshairCursors.OnLightGround(notation);
        var lit = CrosshairCursors.CreateNote(notation);
        var onHead = new Point(head.X + head.Width / 2, head.Y + head.Height / 2);
        var offHead = new Point(onHead.X, head.Y - 2.5 * head.Height);
        var lane = notation.SpanLanes[0];
        var inLane = new Point((lane.Left + lane.Right) / 2, (lane.Top + lane.Bottom) / 2);

        var held = notation.CtrlHeld;
        try
        {
            notation.CtrlHeld = () => false;
            notation.ShowPointerFor(offHead);
            Assert.Same(plain, ground.Cursor);
            notation.CtrlHeld = () => true;
            notation.ShowPointerFor(offHead);
            Assert.Same(lit, ground.Cursor);
            notation.ShowPointerFor(onHead);    // there Ctrl copies the note
            Assert.Same(plain, ground.Cursor);
            notation.ShowPointerFor(inLane);    // there Ctrl marks a span's end: out of the score's reach, the arrow (D566 fourth amendment)
            Assert.Same(Cursors.Arrow, ground.Cursor);
            notation.ShowPointerFor(offHead);
            notation.CtrlHeld = () => false;
            notation.ShowPointerFor(offHead);
            Assert.Same(plain, ground.Cursor);
        }
        finally { notation.CtrlHeld = held; }

        Assert.Same(notation, PointerPlaceKeys.PlayerAt((DependencyObject)notation.FindName("NotationHost")));
        Assert.Same(notation, PointerPlaceKeys.PlayerAt(ground));
        Assert.Null(PointerPlaceKeys.PlayerAt((DependencyObject)notation.FindName("ControlLane")));
    }

    /// <summary>Draws both crosshairs on both grounds to a PNG when ZY_CROSSHAIR_PNG names one (a look at them, not a check).</summary>
    [Fact]
    public void Picture()
    {
        if (Environment.GetEnvironmentVariable("ZY_CROSSHAIR_PNG") is not { Length: > 0 } path) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var teal = (Color)Application.Current.Resources["ZySplitBorderHighlightColor"];
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)), null, new Rect(0, 0, 200, 100));
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xF7, 0xF7, 0xF7)), null, new Rect(200, 0, 200, 100));
                dc.DrawImage(CrosshairCursors.Draw(Color.FromRgb(0xF2, 0xF4, 0xF3), Color.FromRgb(0xF2, 0xF4, 0xF3), null, 64), new Rect(18, 18, 64, 64));
                dc.DrawImage(CrosshairCursors.Draw(teal, CrosshairCursors.CreateRed, Colors.Black, 64), new Rect(118, 18, 64, 64));
                dc.DrawImage(CrosshairCursors.Draw(Colors.Black, Colors.Black, null, 64), new Rect(218, 18, 64, 64));
                dc.DrawImage(CrosshairCursors.Draw(teal, CrosshairCursors.CreateRed, Colors.Black, 64), new Rect(318, 18, 64, 64));
            }
            var picture = new RenderTargetBitmap(400, 100, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var file = System.IO.File.Create(path);
            encoder.Save(file);
        });
    }
}
