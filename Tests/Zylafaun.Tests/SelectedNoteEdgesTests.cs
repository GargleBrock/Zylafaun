using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D111 first amendment (his order 2026-11-22, after a Decompose check: "it's hard to tell
/// while it's still selected because the lines dividing the notes can't be seen ... Have
/// selected notes have black left and right-side borders, no top or bottom borders"): a
/// selected note is white with a one-unit black edge at each end and no outline along its top
/// or bottom. Two selected notes side by side are drawn here and their pixels read.
/// </summary>
public class SelectedNoteEdgesTests
{
    [Fact]
    public void Two_touching_selected_notes_show_black_ends_and_no_top_or_bottom_line()
    {
        RunOnSta(() =>
        {
            var canvas = new Canvas { Width = 80, Height = 12, Background = Brushes.Gray };
            var first = new Rectangle { Width = 40, Height = 10 };
            var second = new Rectangle { Width = 40, Height = 10 };
            NoteChannelLane.PaintSelectedNote(first);
            NoteChannelLane.PaintSelectedNote(second);
            Canvas.SetLeft(first, 0); Canvas.SetTop(first, 1);
            Canvas.SetLeft(second, 40); Canvas.SetTop(second, 1);
            canvas.Children.Add(first);
            canvas.Children.Add(second);

            var px = Render(canvas, 80, 12);

            // The ends: black at x 0, 39 (first note's right end), 40 (second's left), 79.
            foreach (int x in new[] { 0, 39, 40, 79 })
                Assert.True(IsBlack(px(x, 5)), $"x {x} should be black, was {px(x, 5)}");
            // The body: white, from top row to bottom row of the note, no outline.
            foreach (int x in new[] { 5, 20, 34, 45, 60, 74 })
            {
                Assert.True(IsWhite(px(x, 1)), $"top row at x {x} should be white, was {px(x, 1)}");
                Assert.True(IsWhite(px(x, 5)), $"middle at x {x} should be white, was {px(x, 5)}");
                Assert.True(IsWhite(px(x, 10)), $"bottom row at x {x} should be white, was {px(x, 10)}");
            }
        });
    }

    [Fact]
    public void A_stretched_selected_note_keeps_its_edges_one_unit_wide()
    {
        RunOnSta(() =>
        {
            var canvas = new Canvas { Width = 100, Height = 12, Background = Brushes.Gray };
            var note = new Rectangle { Width = 20, Height = 10 };
            NoteChannelLane.PaintSelectedNote(note);
            Canvas.SetTop(note, 1);
            canvas.Children.Add(note);
            Render(canvas, 100, 12);

            note.Width = 90;   // the stretch drag widens it
            var px = Render(canvas, 100, 12);

            Assert.True(IsBlack(px(0, 5)));
            Assert.True(IsBlack(px(89, 5)));
            Assert.True(IsWhite(px(2, 5)), $"x 2 should be white, was {px(2, 5)}");
            Assert.True(IsWhite(px(87, 5)), $"x 87 should be white, was {px(87, 5)}");
        });
    }

    [Fact]
    public void A_note_too_narrow_for_two_edges_stays_plain_white()
    {
        var fill = Assert.IsType<SolidColorBrush>(NoteChannelLane.SelectedNoteFill(2.0));
        Assert.Equal(NoteChannelColors.HighlightColor, fill.Color);
    }

    private static Func<int, int, Color> Render(FrameworkElement element, int w, int h)
    {
        element.Measure(new Size(w, h));
        element.Arrange(new Rect(0, 0, w, h));
        element.UpdateLayout();
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(element);
        var pixels = new byte[w * h * 4];
        bmp.CopyPixels(pixels, w * 4, 0);
        return (x, y) =>
        {
            int i = (y * w + x) * 4;
            return Color.FromArgb(pixels[i + 3], pixels[i + 2], pixels[i + 1], pixels[i]);
        };
    }

    private static bool IsBlack(Color c) => c.R < 40 && c.G < 40 && c.B < 40;
    private static bool IsWhite(Color c) => c.R > 220 && c.G > 220 && c.B > 220;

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
