using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// The figure window and the bar "Entered figures" of the Style Library (ruling C204, twenty-second amendment, 2026-12-30).
/// ZY_FIGURE_PICTURES names a folder the two are drawn into.
/// </summary>
public class FigureWindowTests
{
    private static readonly EnteredFigure Turn = new("Turn", new[] { 1, 1, 1, 1 }, new[] { 1, -1, -1, 1 });

    [Fact]
    public void AClickWritesANote_AClickOnANoteHighlightsIt_AndADragMovesIt()
    {
        OnTheWindow(new EnteredFigureLibrary(), null, window =>
        {
            var staff = window.Staff;
            Point At(double x, int place) => new(x, staff.YOf(place));
            void Click(Point point) { staff.Press(point); staff.Release(); }
            Point HeadOf(int note) => new(staff.CentersOf(staff.Notes)[note], staff.YOf(staff.Notes[note].Place));

            Assert.False(window.PlayButton.IsEnabled);
            foreach (var (x, place) in new[] { (120.0, 4), (200.0, 5), (280.0, 4), (360.0, 3), (440.0, 4) }) Click(At(x, place));
            Assert.Equal(new[] { 4, 5, 4, 3, 4 }, staff.Notes.Select(n => n.Place));
            Assert.Null(window.Entry.Highlighted);
            Assert.True(window.PlayButton.IsEnabled);

            // Between two notes.
            double between = (HeadOf(0).X + HeadOf(1).X) / 2;
            Click(At(between, 9));
            Assert.Equal(new[] { 4, 9, 5, 4, 3, 4 }, staff.Notes.Select(n => n.Place));

            Click(HeadOf(1));
            Assert.Equal(1, window.Entry.Highlighted);
            Assert.Equal(6, staff.Notes.Count);
            Assert.True(window.DoKey(Key.Down, ModifierKeys.None));
            Assert.Equal(8, staff.Notes[1].Place);
            Assert.True(window.TryExecuteKeypadKey(KeypadKey.Num8));
            Assert.Equal(2, staff.Notes[1].Semiquavers);
            Assert.Equal(new[] { KeypadKey.Num8 }, window.Pad.LitKeys);

            staff.Press(HeadOf(1));
            staff.MoveTo(At(HeadOf(1).X, 5));
            staff.MoveTo(At(HeadOf(1).X, 2));
            staff.Release();
            Assert.Equal(2, staff.Notes[1].Place);
            Assert.Equal(1, window.Entry.Highlighted);   // a drag leaves it highlighted
            Click(HeadOf(1));
            Assert.Null(window.Entry.Highlighted);       // a second click on it does not

            Click(HeadOf(1));
            Assert.True(window.DoKey(Key.Delete, ModifierKeys.None));
            Assert.Equal(new[] { 4, 5, 4, 3, 4 }, staff.Notes.Select(n => n.Place));
            Assert.True(window.DoKey(Key.Z, ModifierKeys.Control));
            Assert.Equal(6, staff.Notes.Count);
            Assert.False(window.DoKey(Key.Enter, ModifierKeys.None));
        });
    }

    /// <summary>The user's report of 2026-12-30: "Clicking on it in a staff position doesn't do anything." The window took the press
    /// for a drag of itself, and a right-click for its own menu, before the staff was told of either.</summary>
    [Fact]
    public void TheWindowLeavesAClickOnTheStaffToTheStaff()
    {
        OnTheWindow(new EnteredFigureLibrary(), null, window =>
        {
            foreach (var (x, place) in new[] { (120.0, 4), (300.0, 9), (440.0, -1) })
            {
                var hit = window.InputHitTest(window.Staff.TranslatePoint(new Point(x, window.Staff.YOf(place)), window)) as DependencyObject;
                Assert.Same(window.Staff, hit);
                Assert.True(DialogLiteWindow.IsInteractiveDescendant(hit!));
            }
            // A staff that only shows a figure is no more than the window's surface.
            Assert.False(DialogLiteWindow.IsInteractiveDescendant(new FigureStaffControl()));
        });
    }

    [Fact]
    public void OnlyTheSaveButtonSaves_AndItSaysWhyAFigureCannotBeSaved()
    {
        var figures = new EnteredFigureLibrary();
        OnTheWindow(figures, null, window =>
        {
            foreach (int place in new[] { 4, 5, 4, 3, 4 }) window.Entry.Write(window.Entry.Notes.Count, place);
            Assert.Contains("no name", window.Save());
            window.NameBox.Text = "Turn";
            Assert.True(window.HasUnsaved);
            // No button takes the keyboard: Enter presses none.
            foreach (var button in new[] { window.PlayButton, window.SaveButton, window.CancelButton })
            {
                Assert.False(button.Focusable);
                Assert.False(button.IsDefault);
            }
            Assert.Empty(figures.Figures);
            window.SaveButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pump();
            Assert.False(window.IsVisible);
            Assert.Equal(new[] { "Turn" }, figures.Figures.Select(f => f.Name));
            Assert.Equal(Turn.Moves, figures.Figures[0].Moves);
        });
        OnTheWindow(figures, figures.Figures[0], window =>
        {
            Assert.False(window.HasUnsaved);
            window.NameBox.Text = "Gruppo";
            Assert.Null(window.Save());
            Assert.False(window.HasUnsaved);
            Assert.Equal(new[] { "Gruppo" }, figures.Figures.Select(f => f.Name));
        });
    }

    /// <summary>The last note stands on a crotchet's place, so the notes are beamed back from it.</summary>
    [Fact]
    public void TheQuickNotesAreBeamedByTheCrotchet_AsTheFigureIsSung()
    {
        static int[][] Beams(params int[] lengths) => FigureStaffControl.BeamedGroups(lengths.Append(4).Select(l => new FigureEntry.Note(4, l)).ToList())
            .Select(g => g.ToArray()).ToArray();
        Assert.Equal(new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 } }, Beams(1, 1, 1, 1, 1, 1, 1, 1));
        Assert.Equal(new[] { new[] { 0, 1 }, new[] { 2, 3, 4, 5 } }, Beams(1, 1, 1, 1, 1, 1));
        Assert.Equal(new[] { new[] { 0 }, new[] { 1, 2 } }, Beams(6, 1, 1));
        Assert.Equal(new[] { new[] { 0, 1 } }, Beams(3, 1));
        Assert.Equal(new[] { new[] { 0 }, new[] { 1 }, new[] { 2, 3 } }, Beams(4, 4, 2, 2));
        Assert.Equal(System.TimeSpan.FromMilliseconds(833), FigureWindow.Sounding(FigureEntry.NotesOf(Turn))[^1].StartOffset);
    }

    [Fact]
    public void TheStyleLibrarysBar_ShowsTheListInEveryStyle_WithTwoWeightsForEachFigure()
    {
        const string bar = "ByLengthPitchTogether/" + StyleValueSections.EnteredFigures;
        const string ornament = "ByLengthPitchTogether/AllModes/EnteredOrnamentWeights/", voices = "ByLengthPitchTogether/AllModes/EnteredVoiceToVoiceWeights/";
        var figures = new EnteredFigureLibrary();
        Assert.Null(figures.Save(Turn));
        Assert.Null(figures.Save(new EnteredFigure("Long run", Enumerable.Repeat(1, 12).ToArray(), new[] { 1, 1, 1, -1, -1, 1, 1, 1, -1, -1, -1, -1 })));
        Assert.Null(figures.Save(new EnteredFigure("Dotted", new[] { 6, 1, 1 }, new[] { 1, -1, -1 })));
        var library = new StyleLibrary(figures);
        TestApplication.RunOnApplicationThread(() =>
        {
            var window = new StyleLibraryWindow(library) { Left = -4000, Top = -4000, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual };
            window.Show();
            try
            {
                foreach (string style in new[] { StyleLibrary.Palestrina, StyleLibrary.Lassus, StyleLibrary.Gesualdo })
                {
                    window.ShowStyle(style);
                    Pump();
                    window.OpenGroup(bar);
                    Pump();
                    Assert.Equal("0", Assert.IsType<TextBox>(window.EditorOf(ornament + "Turn")).Text);
                    Assert.Equal("0", Assert.IsType<TextBox>(window.EditorOf(voices + "Long run")).Text);
                    Assert.Null(window.EditorOf(ornament + "Long run"));
                    Assert.NotNull(window.EditorOf("ByLengthPitchTogether/AllModes/EnteredOrnamentsPerHundredCrotchets"));
                    foreach (string button in new[] { "new-figure", "edit:Turn", "delete:Long run" }) Assert.NotNull(window.FigureButtonOf(button));
                }

                // A weight applied is this style's; one typed goes with the figure's new name.
                ((TextBox)window.EditorOf(ornament + "Turn")!).Text = "2";
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(2.0, library.ValuesOf(StyleLibrary.Gesualdo).Single(v => v.Path == ornament + "Turn").Current);
                Assert.Equal(0.0, library.ValuesOf(StyleLibrary.Palestrina).Single(v => v.Path == ornament + "Turn").Current);
                ((TextBox)window.EditorOf(voices + "Turn")!).Text = "4";
                Draw(window, "style-library");
                Assert.Null(figures.Save(Turn with { Name = "Gruppo" }, inPlaceOf: "Turn"));
                Pump();
                Assert.Equal("2", ((TextBox)window.EditorOf(ornament + "Gruppo")!).Text);
                Assert.Equal("4", ((TextBox)window.EditorOf(voices + "Gruppo")!).Text);
                Assert.Null(window.EditorOf(ornament + "Turn"));
                Assert.True(window.ApplyButton.IsEnabled);
                Assert.True(figures.Delete("Gruppo"));
                Pump();
                Assert.False(window.ApplyButton.IsEnabled);
                Assert.Null(window.FigureButtonOf("edit:Gruppo"));
            }
            finally
            {
                window.DiscardTypedValuesForClosing();
                window.Close();
            }
        });
    }

    [Fact]
    public void ThePictureOfTheWindow()
    {
        var figures = new EnteredFigureLibrary();
        OnTheWindow(figures, new EnteredFigure("Flourish", new[] { 3, 1, 1, 1, 1, 1, 2, 2 }, new[] { 1, 1, 1, -1, -2, -1, -1, 1 }), window =>
        {
            window.Entry.Highlight(4);
            Pump();
            Draw(window, "figure-window");
            window.Entry.Highlight(null);
            Assert.Equal(200, window.Pad.Width);
        });
    }

    private static void Draw(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("ZY_FIGURE_PICTURES") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        window.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)(window.ActualWidth * 1.5), (int)(window.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    private static void OnTheWindow(EnteredFigureLibrary figures, EnteredFigure? figure, Action<FigureWindow> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var window = new FigureWindow(figures, figure) { Left = -4000, Top = -4000, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual };
            window.Show();
            try
            {
                Pump();
                body(window);
            }
            finally
            {
                window.CloseWithoutAsking();
            }
        });

    private static void Pump()
    {
        for (int i = 0; i < 4; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}
