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
using Zylafaun.Models.Spans;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.Services.Styles;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// The figure window and the bar "Entered figures" of the Style Library (ruling C204, twenty-second amendment, 2026-12-30).
/// ZY_FIGURE_PICTURES names a folder the two are drawn into.
/// In the alone collection: the window sets the program's one undo history aside.
/// </summary>
[Collection(PianoRollWindowAloneCollection.Name)]
public class FigureWindowTests
{
    private static readonly EnteredFigure Turn = new("Turn", new[] { 1, 1, 1, 1 }, new[] { 1, -1, -1, 1 });

    /// <summary>The thirty-fourth amendment, his words: "creating a figure is no different from working in the score directly."</summary>
    [Fact]
    public void TheStaffIsTheNotation_WithTheScoresOwnClickKeysAndKeypad()
    {
        OnTheWindow(new EnteredFigureLibrary(), null, window =>
        {
            Assert.False(window.PlayButton.IsEnabled);
            // Ctrl+click, off the noteheads, writes a note and leaves it selected.
            CtrlClick(window, bar: 1, quarter: 1, place: 4);
            var note = Assert.Single(Notes(window));
            Assert.Equal(71, note.MidiNoteNum);
            Assert.Same(note, window.RollOfTheFigure.SelectedNote);
            Assert.True(window.PlayButton.IsEnabled);

            // The keypad's length key, by the list at its foot; the arrow keys by semitones, as in the score.
            string listBefore = PianoRollStreamModeSetting.Read().ToString();
            Assert.True(window.TryExecuteKeypadKey(KeypadKey.Num9));
            Settle(window);
            Assert.NotEmpty(Notes(window));
            Assert.Contains(window.Pad.LitKeys, k => k is KeypadKey.Num9 or KeypadKey.Num4);
            Assert.Equal(listBefore, PianoRollStreamModeSetting.Read().ToString());
            int before = window.RollOfTheFigure.SelectedNote!.MidiNoteNum;
            Assert.True(PressKey(window, Key.Up));
            Assert.Equal(before + 1, window.RollOfTheFigure.SelectedNote!.MidiNoteNum);

            // Undo takes the steps back, the written note last.
            for (int i = 0; i < 12 && Notes(window).Count > 0; i++) { UndoRedoManager.Instance.Undo(); Settle(window); }
            Assert.Empty(Notes(window));
            Assert.False(window.PlayButton.IsEnabled);
            Assert.False(window.HasUnsaved);
        });
    }

    /// <summary>The user's report of 2026-12-30: "Clicking on it in a staff position doesn't do anything." The window took the press
    /// for a drag of itself, and a right-click for its own menu, before the staff was told of either.</summary>
    [Fact]
    public void TheWindowLeavesAClickOnTheStaffToTheStaff()
    {
        OnTheWindow(new EnteredFigureLibrary(), null, window =>
        {
            var host = Host(window);
            foreach (var (bar, place) in new[] { (1, 4), (2, 9), (3, -1) })
            {
                var hit = window.InputHitTest(host.TranslatePoint(PointAt(window, bar, 1, place), window)) as DependencyObject;
                Assert.NotNull(hit);
                Assert.True(DialogLiteWindow.IsInteractiveDescendant(hit!));

                // The button's own events, as Windows sends them: the window lets the press and the release through, and the staff takes them.
                MouseButtonEventArgs Send(MouseButton button, RoutedEvent what)
                {
                    var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button) { RoutedEvent = what };
                    ((UIElement)hit!).RaiseEvent(e);
                    return e;
                }
                window.Notation.CtrlHeld = () => true;
                Assert.False(Send(MouseButton.Left, Mouse.PreviewMouseDownEvent).Handled);
                Assert.True(Send(MouseButton.Left, Mouse.MouseDownEvent).Handled);
                Assert.False(Send(MouseButton.Left, Mouse.PreviewMouseUpEvent).Handled);
                Assert.True(Send(MouseButton.Left, Mouse.MouseUpEvent).Handled);
                window.Notation.CtrlHeld = () => false;
                Assert.False(Send(MouseButton.Right, Mouse.PreviewMouseUpEvent).Handled);
            }
        });
    }

    /// <summary>The piano roll and the Notation of the open composition keep their undo history, their marked span and their cursor.</summary>
    [Fact]
    public void WritingAFigure_LeavesTheOpenCompositionAsItWas()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            EditHistory.Reset();
            var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            EditHistory.EnterDocument(score);
            var step = UndoRedoManager.Instance.Push("An edit of the score", () => { }, () => { });
            UndoRedoManager.Instance.Push("Another", () => { }, () => { });
            UndoRedoManager.Instance.Undo();
            MarkedSpans.EditSpan.Set(0, 1000);
            int positions = 0, marks = 0;
            void Position(object? _, PlaybackPositionEventArgs __) => positions++;
            void Mark(object? _, EventArgs __) => marks++;
            PlaybackPositionFeed.Instance.PositionChanged += Position;
            MarkedSpans.EditSpan.Changed += Mark;
            try
            {
                OnTheWindow(new EnteredFigureLibrary(), Turn, window =>
                {
                    Assert.False(UndoRedoManager.Instance.CanUndo);
                    CtrlClick(window, bar: 3, quarter: 1, place: 4);
                    Assert.True(UndoRedoManager.Instance.CanUndo);
                    window.RollOfTheFigure.EditSpan.Set(0, 5000);
                    window.RollOfTheFigure.PlaybackPositions.Publish(2000, PlaybackContentSource.Composition);
                    window.RollOfTheFigure.PlaybackPositions.PublishStopped();
                    Settle(window);
                });
                Assert.Same(step, UndoRedoManager.Instance.NextUndo);
                Assert.Equal("Another", UndoRedoManager.Instance.NextRedo?.Description);
                Assert.True(EditHistory.IsCurrentDocument(score));
                Assert.Equal((0UL, 1000UL), (MarkedSpans.EditSpan.Start!.Value, MarkedSpans.EditSpan.End!.Value));
                Assert.Equal((0, 0), (positions, marks));
            }
            finally
            {
                PlaybackPositionFeed.Instance.PositionChanged -= Position;
                MarkedSpans.EditSpan.Changed -= Mark;
                MarkedSpans.EditSpan.Clear();
                EditHistory.Reset();
            }
        });
    }

    [Fact]
    public void OnlyTheSaveButtonSaves_AndItSaysWhyAFigureCannotBeSaved()
    {
        var figures = new EnteredFigureLibrary();
        OnTheWindow(figures, null, window =>
        {
            Assert.Contains("three notes", SaveAs(window, "Turn"));
            foreach (var (quarter, place) in new[] { (1, 4), (2, 5), (3, 4), (4, 3) }) CtrlClick(window, 1, quarter, place);
            Assert.Equal(4, Notes(window).Count);
            Assert.Contains("no name", window.Save());
            window.NameBox.Text = "Neighbours";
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
            Assert.Equal(new[] { "Neighbours" }, figures.Figures.Select(f => f.Name));
            Assert.Equal(new[] { 1, -1, -1 }, figures.Figures[0].Moves);
            Assert.Equal(new[] { 4, 4, 4 }, figures.Figures[0].Lengths);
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
        static EnteredFigure Of(int[] lengths) => new("a", lengths, new int[lengths.Length]);
        static int[][] BeamsOf(EnteredFigure figure) => FigureStaffControl.BeamedGroups(figure).Select(g => g.ToArray()).ToArray();
        static int[][] Beams(params int[] lengths) => BeamsOf(Of(lengths));
        Assert.Equal(new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 } }, Beams(1, 1, 1, 1, 1, 1, 1, 1));
        Assert.Equal(new[] { new[] { 0, 1 }, new[] { 2, 3, 4, 5 } }, Beams(1, 1, 1, 1, 1, 1));
        Assert.Equal(new[] { new[] { 0 }, new[] { 1, 2 } }, Beams(6, 1, 1));
        Assert.Equal(new[] { new[] { 0, 1 } }, Beams(3, 1));
        Assert.Equal(new[] { new[] { 0 }, new[] { 1 }, new[] { 2, 3 } }, Beams(4, 4, 2, 2));
        // The last note that says its length has its beam too; a figure begun on the beat is beamed from its first note.
        Assert.Equal(new[] { new[] { 0, 1, 2, 3 } }, BeamsOf(Of(new[] { 1, 1, 1 }) with { LastLength = 1, Placement = FigurePlacement.LastNoteEndsImmediatelyBeforeABeat }));
        Assert.Equal(new[] { new[] { 0, 1, 2 }, new[] { 3 } }, BeamsOf(Of(new[] { 1, 1, 2, 2 }) with { Placement = FigurePlacement.FirstNoteStartsOnABeat }));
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

    /// <summary>The two ways of writing that the window's help page gives, step by step, under every entry of the list at the keypad's
    /// foot for the first and under Insert for the second.</summary>
    [Fact]
    public void TheTwoWaysOfTheHelpPage_WriteTheFigure()
    {
        foreach (var entry in new[] { RowStreamMode.Insert, RowStreamMode.Resize, RowStreamMode.Overwrite, RowStreamMode.Decompose })
            OnTheWindowUnder(entry, window =>
            {
                // A length, a Ctrl+click; Escape and another length, and Ctrl+clicks to the right of it.
                window.TryExecuteKeypadKey(KeypadKey.Num8);
                CtrlClick(window, 1, 1, 4);
                Assert.True(PressKey(window, Key.Escape));
                window.TryExecuteKeypadKey(KeypadKey.Num9);
                CtrlClick(window, 1, 1, 5, semiquaver: 2);
                CtrlClick(window, 1, 1, 4, semiquaver: 3);
                CtrlClick(window, 1, 2, 3);
                var (figure, wrong) = FigureOnStaff.Read(window.Piece, "First way");
                Assert.Null(wrong);
                Assert.Equal(new[] { 2, 1, 1 }, figure!.Lengths);
                Assert.Equal(new[] { 1, -1, -1 }, figure.Moves);
            });

        OnTheWindowUnder(RowStreamMode.Insert, window =>
        {
            // The last note, then the lengths of the others in their order.
            CtrlClick(window, 1, 1, 4);
            foreach (var key in new[] { KeypadKey.Num8, KeypadKey.Num9, KeypadKey.Num9, KeypadKey.Num2 })
            {
                Assert.True(window.TryExecuteKeypadKey(key));
                Settle(window);
            }
            Assert.Equal(new[] { 2, 1, 1, 8 }, FigureOnStaff.Read(window.Piece, "Second way").Figure!.Lengths);
        });
    }

    /// <summary>The list at the keypad's foot is one choice for both keypads: the other one shows it. The Gray slider and the Advance list
    /// of this staff leave the score's saved ones alone.</summary>
    [Fact]
    public void TheListAtTheKeypadsFootIsOneChoice_TheGrayAndTheAdvanceAreThisWindowsAlone()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
            try
            {
                var roll = new PianoRollViewModel(null) { Composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) };
                Assert.Equal("Overwrite", roll.KeypadMode!.LaneList!.Selected);
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Insert;
                roll.ShowStreamListEntryInForce();
                Assert.Equal("Insert", roll.KeypadMode!.LaneList!.Selected);
            }
            finally { PianoRollStreamModeSetting.TestOverride = null; }
        });
        var store = new SharedSettingsStore();
        var (gray, advance) = (store.Load().NotationDarkFontGrayPercent, store.Load().NotationAdvance);
        OnTheWindow(new EnteredFigureLibrary(), null, window =>
        {
            var slider = (Slider)window.Notation.FindName("GraySlider");
            slider.Value = slider.Value > slider.Minimum ? slider.Minimum : slider.Maximum;
            var list = (ComboBox)window.Notation.FindName("AdvanceList");
            list.SelectedItem = list.Items.Cast<string>().First(e => e != (string)list.SelectedItem);
            window.Notation.OnAdvanceChosen();   // what a pick in the list calls
            Settle(window);
            Assert.Equal((gray, advance), (store.Load().NotationDarkFontGrayPercent, store.Load().NotationAdvance));
        });
    }

    /// <summary>The thirty-fifth amendment, his three places against the beat: the list shows them in his words, and the figure keeps the one chosen.</summary>
    [Fact]
    public void TheListOfPlacesAgainstTheBeat_IsSavedWithTheFigure_AndItsEntriesFitTheBox()
    {
        var figures = new EnteredFigureLibrary();
        Assert.Null(figures.Save(Turn));
        foreach (var (placement, words) in EnteredFigure.Placements)
            OnTheWindow(figures, figures.Figures[0], window =>
            {
                var list = window.PlacementList;
                Assert.Equal(3, list.Items.Count);
                bool same = window.Placement == placement;
                list.SelectedItem = words;
                Assert.Equal(placement, window.Placement);
                Assert.Equal(!same, window.HasUnsaved);
                var text = new TextBlock { Text = words, FontFamily = list.FontFamily, FontSize = list.FontSize, FontWeight = list.FontWeight };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.InRange(text.DesiredSize.Width, 1, list.ActualWidth - 8);
                Assert.False(string.IsNullOrWhiteSpace(Zylafaun.Views.Help.HelpCard.GetText(list)));
                Draw(window, "figure-window-" + placement);
                Assert.Null(window.Save());
                Assert.Equal(placement, figures.Figures[0].Placement);
                Assert.Equal(Turn.Lengths, figures.Figures[0].Lengths);
            });
    }

    [Fact]
    public void ThePictureOfTheWindow()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (name, figure) in new (string, EnteredFigure?)[]
        {
            ("figure-window", new EnteredFigure("Flourish", new[] { 3, 1, 1, 1, 1, 1, 2, 2 }, new[] { 1, 1, 1, -1, -2, -1, -1, 1 })),
            ("figure-window-empty", null),
            ("figure-window-tied", new EnteredFigure("Tied", new[] { 5, 1, 1, 1, 6, 1, 1 }, new[] { -1, -1, 1, 1, -1, -1, 1 })),
        })
        {
            clock.Restart();
            OnTheWindow(new EnteredFigureLibrary(), figure, window =>
            {
                long opened = clock.ElapsedMilliseconds;
                Settle(window);
                Draw(window, name);
                if (Environment.GetEnvironmentVariable("ZY_FIGURE_PICTURES") is { Length: > 0 } folder)
                    File.AppendAllText(Path.Combine(folder, "times.txt"), $"{name}: shown after {opened} ms, drawn after {clock.ElapsedMilliseconds} ms{Environment.NewLine}");
                Assert.Equal(200, window.Pad.Width);
                Assert.Equal(1, Host(window).Bounds!.StaffSystems.SelectMany(s => s.Bars).Max(b => b.Bars.Count));
            });
        }
    }

    // ── The staff, as a hand uses it ─────────────────────────────────────────

    private static AlphaTabEngineHost Host(FigureWindow window) => (AlphaTabEngineHost)window.Notation.FindName("NotationHost");

    private static System.Collections.Generic.List<ZyNote> Notes(FigureWindow window) => NoteTies.OrderedNotesOnChannel(window.Piece.Measures, FigureOnStaff.StaffOf(window.Piece));

    /// <summary>Waits until the staff is drawn as the piece now stands.</summary>
    private static void Settle(FigureWindow window)
    {
        Pump();
        Assert.True(NotationSpanLaneTests.PumpUntil(() => { window.UpdateLayout(); return Host(window).Bounds != null && window.Notation.BuildMap != null && window.Notation.IsDrawn; }, 20000), "the staff should be drawn");
        Pump();
    }

    /// <summary>A point of the staff: a crotchet of a bar and a semiquaver of it, and a place in half spaces above the bottom line.</summary>
    private static Point PointAt(FigureWindow window, int bar, int quarter, int place, int semiquaver = 0)
    {
        var box = Host(window).Bounds!.StaffSystems.SelectMany(s => s.Bars).First(b => b.Index == bar - 1);
        var lines = box.Bars[0].VisualBounds;
        // The place in time is found among the bar's points, as the click itself finds it.
        ulong wanted = window.Piece.Measures[bar - 1].StartTime + (ulong)(quarter - 1) * ChrononTime.CHRONONS_PER_QUARTER_NOTE + (ulong)semiquaver * ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        double y = lines.Y + lines.H - place * lines.H / 8;
        for (double x = lines.X + 1; x < lines.X + lines.W; x++)
            if (window.Notation.TryNoteAt(new Point(x, y), out _, out ulong at, out _) && at == wanted) return new Point(x + 2, y);
        throw new Xunit.Sdk.XunitException($"no point of bar {bar} stands for quarter {quarter}");
    }

    private static void CtrlClick(FigureWindow window, int bar, int quarter, int place, int semiquaver = 0)
    {
        Settle(window);
        window.Notation.CtrlHeld = () => true;
        Assert.True(window.Notation.BeginCtrlBoxPress(PointAt(window, bar, quarter, place, semiquaver)));
        window.Notation.EndSelectionPress();
        window.Notation.CtrlHeld = () => false;
        Settle(window);
    }

    private static bool PressKey(FigureWindow window, Key key)
    {
        var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };
        window.Notation.RaiseEvent(press);
        Settle(window);
        return press.Handled;
    }

    private static string? SaveAs(FigureWindow window, string name)
    {
        window.NameBox.Text = name;
        string? refusal = window.Save();
        window.NameBox.Text = "";
        return refusal;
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

    /// <summary>An empty window with that entry in force in the list at the keypad's foot. The override counts on the thread that sets it.</summary>
    private static void OnTheWindowUnder(RowStreamMode entry, Action<FigureWindow> body) => OnTheWindow(new EnteredFigureLibrary(), null, window =>
    {
        PianoRollStreamModeSetting.TestOverride = entry;
        try { body(window); }
        finally { PianoRollStreamModeSetting.TestOverride = null; }
    });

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
