using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// A small vertical strip dialog showing prime tuplet divisors.
/// Appears at the mouse cursor. Black numbers on a white strip
/// with inverse highlight on hover.
/// </summary>
public partial class TupletStripWindow : Window
{
    // D458 second and third amendments: only primes the whole note divides exactly. Since the
    // third (a whole note 2^13 x 3^4 x 5^2 x 7 x 11 x 13 x 17 x 19 x 23 chronons) every prime
    // to 23 does; 19, never offered before, is offered with them. A split that does not
    // divide the selected note exactly (a 13 inside a 13) is refused by ApplyTuplet.
    private static readonly int[] TupletPrimes = [3, 5, 7, 11, 13, 17, 19, 23];
    private bool _closing;

    /// <summary>
    /// The tuplet divisor chosen by the user, or 0 if cancelled.
    /// </summary>
    public int SelectedTuplet { get; private set; }

    public TupletStripWindow()
    {
        InitializeComponent();
        PopulateItems();
        PositionAtCursor();
        ContentRendered += (_, _) => CenterVerticallyAtCursor();
        Deactivated += (_, _) => { if (!_closing && IsVisible) { _closing = true; Close(); } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { _closing = true; Close(); } };
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    private double _cursorDipY;

    private void PositionAtCursor()
    {
        if (!GetCursorPos(out var pt)) return;

        var mainWin = Application.Current.MainWindow;
        var source = mainWin != null ? PresentationSource.FromVisual(mainWin) : null;
        if (source?.CompositionTarget != null)
        {
            var dip = source.CompositionTarget.TransformFromDevice.Transform(new Point(pt.X, pt.Y));
            Left = dip.X;
            _cursorDipY = dip.Y;
            Top = dip.Y;
        }
        else
        {
            Left = pt.X;
            _cursorDipY = pt.Y;
            Top = pt.Y;
        }
    }

    private void CenterVerticallyAtCursor()
    {
        Top = _cursorDipY - ActualHeight / 2.0;
    }

    private void PopulateItems()
    {
        foreach (int prime in TupletPrimes)
        {
            var text = new TextBlock
            {
                Text = prime.ToString(),
                FontFamily = new FontFamily("Book Antiqua"),
                FontSize = 18,
                FontWeight = FontWeights.Normal,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var item = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(7, 4, 7, 4),
                Cursor = Cursors.Hand,
                Child = text,
                Tag = prime
            };

            item.MouseEnter += (s, _) =>
            {
                if (s is Border b && b.Child is TextBlock t)
                { b.Background = Brushes.Black; t.Foreground = Brushes.White; }
            };
            item.MouseLeave += (s, _) =>
            {
                if (s is Border b && b.Child is TextBlock t)
                { b.Background = Brushes.White; t.Foreground = Brushes.Black; }
            };
            item.MouseLeftButtonDown += Item_Click;

            TupletItems.Items.Add(item);
        }
    }

    private void Item_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border b && b.Tag is int prime)
        {
            _closing = true;
            SelectedTuplet = prime;
            DialogResult = true;
        }
    }
}
