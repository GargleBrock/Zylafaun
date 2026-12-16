using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D541 (his order 2026-11-22): a circular menu whose options stand round the point it opens
/// on, every one the same distance away; with the keypad open, J opens it with the keypad's
/// modes (N notes, R rests, A articulations, C chords, M MIDI record) and L with the entries of
/// the drop list at the keypad's foot (D541 second amendment; M opened the first until then).
/// </summary>
public class RadialMenuTests
{
    [Fact]
    public void The_options_stand_on_one_circle_evenly_spaced_the_first_at_the_top()
    {
        var centres = RadialMenu.OptionCentres(5, 78);
        Assert.Equal(5, centres.Length);
        foreach (var p in centres)
            Assert.Equal(78, Math.Sqrt(p.X * p.X + p.Y * p.Y), 6);
        Assert.Equal(0, centres[0].X, 6);
        Assert.Equal(-78, centres[0].Y, 6);   // straight above the centre
        Assert.True(centres[1].X > 0, "the second is clockwise, to the right");
        for (int i = 0; i < 5; i++)
        {
            var a = centres[i];
            var b = centres[(i + 1) % 5];
            double gap = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            Assert.Equal(2 * 78 * Math.Sin(Math.PI / 5), gap, 6);
        }
    }

    [Fact]
    public void The_keypads_five_modes_are_offered_with_the_showing_one_lit()
    {
        var mode = PianoRollMode("NOTES");
        var picked = new List<KeypadKey>();
        var items = PianoRollView.KeypadModeMenuItems(mode, picked.Add);

        // D541 third amendment: the palette's name alone, in the L menu's word size, no caption.
        // D555: the Pitches page is the sixth, letter P.
        Assert.Equal(new[] { "Notes", "Rests/Artifacts", "Articulations", "Chords", "MIDI record", "Pitches" },
            items.Select(i => PianoRollView.UnfoldedName(i.Header)));
        Assert.All(items, i => Assert.Equal(PianoRollView.ApplyMenuWordSize, i.HeaderFontSize));
        Assert.All(items, i => Assert.Equal(string.Empty, i.Caption));
        Assert.Equal(new[] { true, false, false, false, false, false }, items.Select(i => i.IsCurrent));
        // D541 second amendment: J opens and closes the menu, so M picks MIDI record.
        Assert.Equal(new Key?[] { Key.N, Key.R, Key.A, Key.C, Key.M, Key.P }, items.Select(i => i.AccessKey));

        foreach (var item in items) item.Picked!();
        Assert.Equal(new[] { KeypadKey.FuncN, KeypadKey.FuncR, KeypadKey.FuncA, KeypadKey.FuncH, KeypadKey.FuncM, KeypadKey.FuncP }, picked);
    }

    [Fact]
    public void The_menu_draws_its_options_round_the_centre()
    {
        RunOnSta(() =>
        {
            var items = PianoRollView.KeypadModeMenuItems(PianoRollMode("CHORDS"), _ => { });
            var menu = new RadialMenu(items, Key.M);
            Assert.Equal(6, menu.OptionCircles.Count);   // D555: Pitches is the sixth
            var canvas = (Canvas)menu.Content;
            double side = RadialMenu.Side;
            canvas.Measure(new Size(side, side));
            canvas.Arrange(new Rect(0, 0, side, side));
            canvas.UpdateLayout();

            foreach (var circle in menu.OptionCircles)
            {
                double cx = Canvas.GetLeft(circle) + circle.Width / 2 - side / 2;
                double cy = Canvas.GetTop(circle) + circle.Height / 2 - side / 2;
                Assert.Equal(RadialMenu.RingRadius, Math.Sqrt(cx * cx + cy * cy), 6);
            }
            Assert.Equal(new SolidColorBrush(RadialMenu.LitColor).Color,
                ((SolidColorBrush)menu.OptionCircles[3].BorderBrush).Color);   // C lit
            AssertEveryNameFitsItsCircle(menu);

            // A picture for the session's eye, written beside the test run.
            int px = (int)Math.Ceiling(side * 2.25);
            var bmp = new RenderTargetBitmap(px, px, 96 * 2.25, 96 * 2.25, PixelFormats.Pbgra32);
            bmp.Render(canvas);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            string path = Path.Combine(AppContext.BaseDirectory, "radial-menu-render.png");
            using var file = File.Create(path);
            encoder.Save(file);
            menu.Close();
        });
    }

    [Fact]
    public void The_L_menu_offers_the_keypad_foot_lists_six_entries_with_the_one_in_force_lit()
    {
        var picked = new List<string>();
        var items = PianoRollView.KeypadApplyMenuItems(Zylafaun.Services.Settings.RowStreamMode.Decompose, picked.Add);

        Assert.Equal(new[] { "Insert", "Insert all", "Resize", "Resize all", "Overwrite", "Decompose" }, items.Select(i => i.Header));
        Assert.Equal(new[] { false, false, false, false, false, true }, items.Select(i => i.IsCurrent));
        foreach (var item in items) item.Picked!();
        Assert.Equal(items.Select(i => i.Header), picked);

        RunOnSta(() =>
        {
            var menu = new RadialMenu(items, Key.L);
            Assert.Equal(6, menu.OptionCircles.Count);
            var canvas = (Canvas)menu.Content;
            double side = RadialMenu.Side;
            canvas.Measure(new Size(side, side));
            canvas.Arrange(new Rect(0, 0, side, side));
            canvas.UpdateLayout();
            AssertEveryNameFitsItsCircle(menu);
            int px = (int)Math.Ceiling(side * 2.25);
            var bmp = new RenderTargetBitmap(px, px, 96 * 2.25, 96 * 2.25, PixelFormats.Pbgra32);
            bmp.Render(canvas);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(AppContext.BaseDirectory, "radial-menu-apply-render.png"));
            encoder.Save(file);
            menu.Close();
        });
    }

    [Fact]
    public void A_pick_closes_the_menu_and_then_runs_the_option()
    {
        RunOnSta(() =>
        {
            int runs = 0;
            var items = new List<RadialMenuItem>
            {
                new() { Header = "X", Picked = () => runs++ },
                new() { Header = "Y" }
            };
            var menu = new RadialMenu(items, null);
            bool closed = false;
            menu.Closed += (_, __) => closed = true;
            menu.Pick(items[0]);
            Assert.True(closed);
            Assert.Equal(1, runs);
        });
    }

    /// <summary>
    /// D541 fourth amendment (his order 2026-11-24): "Hitting the J key while the L key menu is
    /// open should switch the menu to the J key menu." The switch key closes the menu with
    /// nothing picked, and the other menu's opening runs only after it has gone; the key that
    /// opened the menu still closes it alone.
    /// </summary>
    [Fact]
    public void The_switch_key_closes_the_menu_unpicked_and_then_opens_the_other()
    {
        RunOnSta(() =>
        {
            int picks = 0, switches = 0;
            var items = new List<RadialMenuItem> { new() { Header = "Insert", Picked = () => picks++ } };

            var lMenu = new RadialMenu(items, Key.L, Key.J, () => switches++);
            bool closed = false;
            lMenu.Closed += (_, __) => closed = true;
            Assert.True(lMenu.HandleKey(Key.J));
            Assert.True(closed);
            Assert.Equal(0, switches);   // not yet: it waits for the closed window to be gone
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { },
                System.Windows.Threading.DispatcherPriority.Background);
            Assert.Equal(1, switches);
            Assert.Equal(0, picks);

            // The opening key closes without switching.
            var again = new RadialMenu(items, Key.L, Key.J, () => switches++);
            Assert.True(again.HandleKey(Key.L));
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { },
                System.Windows.Threading.DispatcherPriority.Background);
            Assert.Equal(1, switches);

            // A menu with no switch key does not take the letter.
            var plain = new RadialMenu(items, Key.L);
            Assert.False(plain.HandleKey(Key.J));
            plain.Close();
        });
    }

    /// <summary>
    /// D541 fourth amendment (his order 2026-11-24): "Make the background of the encompassing
    /// circle that holds the menu items much more transparent." The disc covers a third at most;
    /// the options' circles stay solid.
    /// </summary>
    [Fact]
    public void The_disc_behind_the_options_is_mostly_see_through_and_the_options_solid()
    {
        RunOnSta(() =>
        {
            var items = PianoRollView.KeypadModeMenuItems(PianoRollMode("NOTES"), _ => { });
            var menu = new RadialMenu(items, Key.J);
            var canvas = (Canvas)menu.Content;
            var ground = canvas.Children.OfType<System.Windows.Shapes.Ellipse>()
                .OrderByDescending(e => e.Width).First();
            byte alpha = ((SolidColorBrush)ground.Fill).Color.A;
            Assert.Equal(RadialMenu.GroundAlpha, alpha);
            Assert.True(alpha <= 0x60, $"the disc covers {alpha * 100 / 255}%");
            Assert.All(menu.OptionCircles, c => Assert.Equal(0xFF, ((SolidColorBrush)c.Background).Color.A));
            menu.Close();
        });
    }

    /// <summary>
    /// Every option's words stand inside its circle (measured after layout): no line wider than
    /// the room the header is given, no word broken where no fold was written (a header with no
    /// space, slash or written fold is one line), and the text's box inside the circle's inner
    /// edge at all four corners.
    /// </summary>
    private static void AssertEveryNameFitsItsCircle(RadialMenu menu)
    {
        double inner = RadialMenu.OptionDiameter / 2 - 2;   // inside the 2-unit edge
        foreach (var circle in menu.OptionCircles)
        {
            var stack = (StackPanel)circle.Child;
            var header = (TextBlock)stack.Children[0];
            string shown = PianoRollView.UnfoldedName(header.Text);
            Assert.True(header.ActualWidth <= RadialMenu.OptionDiameter - 6 + 0.5,
                $"'{shown}' is {header.ActualWidth} wide");
            if (!header.Text.Contains(' ') && !header.Text.Contains('/') && !header.Text.Contains('\n'))
                Assert.True(header.ActualHeight < header.FontSize * 2,
                    $"'{shown}' runs to more than one line ({header.ActualHeight} tall)");
            Assert.True(stack.ActualHeight <= RadialMenu.OptionDiameter - 8,
                $"'{shown}' stands {stack.ActualHeight} tall");

            // The text's box (its widest line, its whole height) against the circle's inner edge.
            double halfW = header.ActualWidth / 2, halfH = stack.ActualHeight / 2;
            double reach = Math.Sqrt(halfW * halfW + halfH * halfH);
            Assert.True(reach <= inner + 1.0,
                $"'{shown}' reaches {reach:F1} from the centre; the circle's inner edge is {inner}");
        }
    }

    private static KeypadModeDefinition PianoRollMode(string name)
    {
        var mode = new KeypadModeDefinition { Name = name };
        mode.KeyDefinitions[KeypadKey.FuncN] = new KeypadButtonDefinition { Content = "Notes" };
        mode.KeyDefinitions[KeypadKey.FuncR] = new KeypadButtonDefinition { Content = "Rests/Artifacts" };
        mode.KeyDefinitions[KeypadKey.FuncA] = new KeypadButtonDefinition { Content = "Articulations" };
        mode.KeyDefinitions[KeypadKey.FuncH] = new KeypadButtonDefinition { Content = "Chords" };
        mode.KeyDefinitions[KeypadKey.FuncM] = new KeypadButtonDefinition { Content = "MIDI" };
        mode.KeyDefinitions[KeypadKey.FuncP] = new KeypadButtonDefinition { Content = "Pitches" };   // D555
        return mode;
    }

    private static void RunOnSta(Action body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
