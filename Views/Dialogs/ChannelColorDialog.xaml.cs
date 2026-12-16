using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Zylafaun.Services.Colors;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// One channel as the color window's palette shows it (ruling D522): its number (shown in
/// the middle of its patch), its name (the patch's tooltip), its color, whether that color
/// has been chosen in this window, and whether it is the channel being colored now.
/// </summary>
public sealed record ChannelColorPatch(int Number, string Name, Color Color, bool Chosen, bool IsBeingColored);

/// <summary>
/// The color window (ruling D522, his order 2026-11-17; replaces the twenty fixed swatches).
/// <para>
/// <b>The palette</b>, at the top, holds a patch for every channel of the composition
/// (D522 second amendment, 2026-11-22: before it, only the channels whose color had been
/// chosen here) — filled with the channel's color, no border, the channel's number in the
/// middle — and a bordered patch for the channel being colored, which shows the color the
/// disk and band hold; for a channel whose color was never chosen that patch is an empty
/// outline until a color is picked. A click on another channel's patch starts from its color.
/// The patches are small with wide gaps between them; the palette keeps its size.
/// </para>
/// <para>
/// <b>The disk</b>: hue round it (red at the top, green lower right, blue lower left),
/// saturation along the radius, white at the center. <b>The band</b>, 12 pixels outside the
/// disk: brightness, white at the top to black at the bottom on both sides, set by dragging
/// its radius line (<see cref="ColorWheel"/> holds the arithmetic).
/// </para>
/// <para>
/// <b>Contrast / Note Lanes</b> (D522 first amendment, 2026-11-18), the two-state button under
/// the palette: Contrast fills the palette behind the squares with the color the disk and band
/// hold; Note Lanes shows the piano roll's note lanes a third as high, no squares, and the
/// channels' colors as notes scattered at random, with no borders (D522 second amendment;
/// <see cref="PaletteNoteScatter"/>; before it, a staircase).
/// </para>
/// </summary>
public partial class ChannelColorDialog : DialogLiteWindow
{
    // The wheel's geometry, in device-independent pixels on the 320 x 320 canvas.
    internal const double Center = 160.0;
    internal const double DiskRadius = 118.0;
    internal const double BandInner = DiskRadius + 12.0;   // his "at least a 10-pixel margin"
    internal const double BandOuter = BandInner + 22.0;

    /// <summary>The patches' size and the gaps between them (D522: smaller patches, wider gaps).</summary>
    internal const double PatchSize = 28.0;
    private const double PatchGapX = 16.0;
    private const double PatchGapY = 14.0;

    /// <summary>The background button's two labels: the start (Contrast) and the other state.</summary>
    internal const string ContrastLabel = "Contrast";
    internal const string NoteLanesLabel = "Note Lanes";

    /// <summary>Whether the button stood on Note Lanes when a window last closed; kept while
    /// the program runs (false, Contrast, at the start).</summary>
    internal static bool LastShowsNoteLanes { get; set; }

    /// <summary>True while the palette shows the note lanes and the scattered notes.</summary>
    internal bool ShowsNoteLanes { get; private set; }

    private readonly List<ChannelColorPatch> _shown;
    private readonly ChannelColorPatch _being;
    private double _hue, _saturation, _brightness;

    /// <summary>True once a color has been picked in this window — on the disk, on the band,
    /// or from another patch. Until then an unchosen channel's patch stays an empty outline.</summary>
    private bool _touched;

    private enum Drag { None, Disk, Band }
    private Drag _drag;

    /// <summary>The color the disk and band hold; the window's answer when OK is clicked.</summary>
    public Color SelectedColor { get; private set; }

    /// <param name="start">The color the disk and band start on: the channel's color now.</param>
    /// <param name="channels">The composition's channels, the one being colored marked; null
    /// (or none marked) where no channel is being colored, as in Settings, Asset Mode Note
    /// Colour: the palette then holds one bordered patch for the color being set.</param>
    public ChannelColorDialog(Color start, IReadOnlyList<ChannelColorPatch>? channels = null)
    {
        InitializeComponent();

        _shown = PatchesToShow(start, channels);
        _being = _shown.First(p => p.IsBeingColored);

        (_hue, _saturation, _brightness) = ColorWheel.Decompose(new RgbColor(start.R, start.G, start.B));
        SelectedColor = Color.FromRgb(start.R, start.G, start.B);

        ShowsNoteLanes = LastShowsNoteLanes;
        ShowBackgroundToggle();

        Loaded += (_, _) =>
        {
            DrawWheel();
            ShowPick();
        };
        ShowPick();
    }

    /// <summary>
    /// The patches the palette shows, in the composition's order: every channel, its color
    /// chosen here or still the automatic one (D522 second amendment, his words 2026-11-22:
    /// "Contrast mode is supposed to display all the buttons so one can see how well the
    /// colors contrast"), the channel being colored among them. With no channel marked as
    /// being colored, one patch with no number stands for the color being set.
    /// </summary>
    internal static List<ChannelColorPatch> PatchesToShow(Color start, IReadOnlyList<ChannelColorPatch>? channels)
    {
        var list = (channels ?? Array.Empty<ChannelColorPatch>()).ToList();
        if (!list.Any(c => c.IsBeingColored))
            list.Add(new ChannelColorPatch(0, "", start, Chosen: true, IsBeingColored: true));
        return list;
    }

    /// <summary>The patches shown, for a test.</summary>
    internal IReadOnlyList<ChannelColorPatch> ShownPatches => _shown;

    /// <summary>Whether the bordered patch is filled with the color held (false: an empty outline).</summary>
    internal bool BeingColoredPatchFilled => _being.Chosen || _touched;

    // ── Picking ──────────────────────────────────────────────────────────────

    /// <summary>Picks on the disk: an angle (degrees clockwise from the top) and a distance
    /// from the center as a fraction of the radius.</summary>
    internal void PickOnDisk(double angleDegrees, double radiusFraction)
    {
        _hue = ColorWheel.HueAt(angleDegrees);
        _saturation = Math.Clamp(radiusFraction, 0.0, 1.0);
        _touched = true;
        ShowPick();
    }

    /// <summary>Sets the band's radius line at an angle (degrees clockwise from the top).</summary>
    internal void PickOnBand(double angleDegrees)
    {
        double angle = ((angleDegrees % 360.0) + 360.0) % 360.0;
        _bandAngle = angle;
        _brightness = ColorWheel.BrightnessAt(angle);
        _touched = true;
        ShowPick();
    }

    /// <summary>Starts from another channel's color: the disk and band move to it.</summary>
    internal void TakePatchColor(ChannelColorPatch patch)
    {
        (_hue, _saturation, _brightness) = ColorWheel.Decompose(new RgbColor(patch.Color.R, patch.Color.G, patch.Color.B));
        _bandAngle = null;
        _touched = true;
        ShowPick();
    }

    /// <summary>Where the band's line stands; null puts it on the right-hand side for the
    /// brightness held (a picked angle is kept, so the line stays where it was dragged).</summary>
    private double? _bandAngle;

    private double BandAngle => _bandAngle ?? ColorWheel.BandAngleFor(_brightness);

    /// <summary>Recomputes the color held and shows it: marker, band line, patches, background.</summary>
    private void ShowPick()
    {
        var rgb = ColorWheel.Compose(_hue, _saturation, _brightness);
        SelectedColor = Color.FromRgb(rgb.R, rgb.G, rgb.B);

        // The marker on the disk.
        double a = _hue * Math.PI / 180.0;
        double r = _saturation * DiskRadius;
        double mx = Center + r * Math.Sin(a), my = Center - r * Math.Cos(a);
        Canvas.SetLeft(DiskMarkerOuter, mx - DiskMarkerOuter.Width / 2);
        Canvas.SetTop(DiskMarkerOuter, my - DiskMarkerOuter.Height / 2);
        Canvas.SetLeft(DiskMarkerInner, mx - DiskMarkerInner.Width / 2);
        Canvas.SetTop(DiskMarkerInner, my - DiskMarkerInner.Height / 2);

        // The band's radius line, across the band and a little past it each side.
        double b = BandAngle * Math.PI / 180.0;
        double sin = Math.Sin(b), cos = Math.Cos(b);
        foreach (var line in new[] { BandLineOuter, BandLine })
        {
            line.X1 = Center + (BandInner - 3) * sin; line.Y1 = Center - (BandInner - 3) * cos;
            line.X2 = Center + (BandOuter + 3) * sin; line.Y2 = Center - (BandOuter + 3) * cos;
        }

        BuildPatches();
        ShowBackground();
    }

    // ── The palette ──────────────────────────────────────────────────────────

    private void BuildPatches()
    {
        PatchPanel.Children.Clear();
        foreach (var patch in _shown)
        {
            bool being = patch.IsBeingColored;
            Color fill = being ? SelectedColor : patch.Color;
            bool filled = !being || BeingColoredPatchFilled;

            // An empty outline stands on the Contrast background: the color held.
            Color behind = filled ? fill : SelectedColor;
            var text = ColorWheel.TextOn(new RgbColor(behind.R, behind.G, behind.B));

            var border = new Border
            {
                Width = PatchSize,
                Height = PatchSize,
                Margin = new Thickness(0, 0, PatchGapX, PatchGapY),
                Background = filled ? new SolidColorBrush(fill) : Brushes.Transparent,
                BorderBrush = being ? Brushes.White : null,
                BorderThickness = being ? new Thickness(2) : new Thickness(0),
                Child = patch.Number > 0
                    ? new TextBlock
                    {
                        Text = patch.Number.ToString(),
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(text.R, text.G, text.B)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    }
                    : null,
                ToolTip = being
                    ? (patch.Name.Length > 0 ? $"{patch.Name}: the channel being colored" : "The color being set")
                    : $"{patch.Name}: click to start from its color",
                Cursor = being ? null : Cursors.Hand,
            };
            if (!being)
            {
                var p = patch;
                border.MouseLeftButtonDown += (_, e) => { TakePatchColor(p); e.Handled = true; };
            }
            PatchPanel.Children.Add(border);
        }
    }

    // ── Contrast / Note Lanes ────────────────────────────────────────────────

    private void BackgroundToggle_Click(object sender, RoutedEventArgs e)
    {
        ShowsNoteLanes = !ShowsNoteLanes;
        LastShowsNoteLanes = ShowsNoteLanes;
        ShowBackgroundToggle();
        BuildPatches();
        ShowBackground();
    }

    /// <summary>The button reads the state it is in: Contrast (the start, top edge lit) or
    /// Note Lanes (bottom edge lit).</summary>
    private void ShowBackgroundToggle()
    {
        BackgroundToggle.Content = ShowsNoteLanes ? NoteLanesLabel : ContrastLabel;
        Controls.SplitBorderToggle.SetState(BackgroundToggle,
            ShowsNoteLanes ? Controls.SplitBorderToggleState.Alternate : Controls.SplitBorderToggleState.Initial);
    }

    private void ShowBackground()
    {
        if (ShowsNoteLanes)
        {
            PatchPanel.Visibility = Visibility.Collapsed;
            PaletteArea.Background = new SolidColorBrush(NoteLaneWhiteRow);
            DrawNoteLanes();
            LaneBackground.Visibility = Visibility.Visible;
        }
        else
        {
            LaneBackground.Visibility = Visibility.Collapsed;
            LaneBackground.Children.Clear();
            PatchPanel.Visibility = Visibility.Visible;
            PaletteArea.Background = new SolidColorBrush(SelectedColor);
        }
    }

    // The piano roll's note lanes (NoteChannelLane): the black keys' rows black, the white
    // keys' rows dark grey, a line between B and C and between E and F at the brightness
    // set in Settings. D522 first amendment: a third of the 14-pixel rows D522 drew.
    private static readonly Color NoteLaneBlackRow = Color.FromRgb(0, 0, 0);
    private static readonly Color NoteLaneWhiteRow = Color.FromRgb(52, 52, 52);
    internal const double NoteLaneRowHeight = 14.0 / 3.0;

    /// <summary>The palette's inside, within its border: the area the lanes and notes fill.</summary>
    internal Size PaletteInside
    {
        get
        {
            var edge = PaletteArea.BorderThickness;
            double outerWidth = PaletteArea.ActualWidth > 0 ? PaletteArea.ActualWidth : 360.0;
            return new Size(Math.Max(0, outerWidth - edge.Left - edge.Right),
                            Math.Max(0, PaletteArea.Height - edge.Top - edge.Bottom));
        }
    }

    /// <summary>The notes drawn, in the scatter's order: where each stands and whose color
    /// it carries. Rebuilt with every change of the color held, in the same places.</summary>
    internal IReadOnlyList<(PaletteNote Place, ChannelColorPatch Channel)> DrawnNotes => _drawnNotes;
    private readonly List<(PaletteNote, ChannelColorPatch)> _drawnNotes = new();

    /// <summary>The seed the notes are scattered by: drawn anew each time a window opens, so
    /// each opening shows another scatter, and kept while it is open, so the notes stay where
    /// they are while a color is picked (D522 second amendment).</summary>
    internal int ScatterSeed { get; set; } = Random.Shared.Next();

    private void DrawNoteLanes()
    {
        LaneBackground.Children.Clear();
        _drawnNotes.Clear();
        var inside = PaletteInside;
        double width = inside.Width;
        int rows = PaletteNoteScatter.RowsIn(inside.Height, NoteLaneRowHeight);
        bool[] black = { false, true, false, true, false, false, true, false, true, false, true, false };
        const int topPitch = 77;   // F5 at the top row, so B/C and E/F lines fall in view

        // The white keys' rows are the palette's own background; the black keys' rows go on it.
        for (int i = 0; i < rows; i++)
        {
            int pc = ((topPitch - i) % 12 + 12) % 12;
            if (black[pc])
            {
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Width = width,
                    Height = NoteLaneRowHeight,
                    Fill = new SolidColorBrush(NoteLaneBlackRow),
                    IsHitTestVisible = false,
                };
                Canvas.SetTop(rect, i * NoteLaneRowHeight);
                LaneBackground.Children.Add(rect);
            }

            if (i == 0) continue;
            int above = ((topPitch - i + 1) % 12 + 12) % 12;
            bool bc = above == 0 && pc == 11;
            bool ef = above == 5 && pc == 4;
            if (!bc && !ef) continue;
            double percent = bc
                ? Controls.NoteChannelLane.BCBoundaryLineBrightnessPercent
                : Controls.NoteChannelLane.EFBoundaryLineBrightnessPercent;
            byte level = (byte)Math.Clamp((int)Math.Round(255.0 * Math.Clamp(percent, 0, 100) / 100.0), 0, 255);
            var line = new System.Windows.Shapes.Line
            {
                X1 = 0, X2 = width,
                Y1 = i * NoteLaneRowHeight, Y2 = i * NoteLaneRowHeight,
                Stroke = new SolidColorBrush(Color.FromRgb(level, level, level)),
                StrokeThickness = 1.0,
                IsHitTestVisible = false,
            };
            LaneBackground.Children.Add(line);
        }

        // The channels' colors as notes scattered at random, taking the palette's order in
        // turn and starting it again when it runs out. No note has a border (D522 second
        // amendment, his words 2026-11-22: "the notes must not have borders"); the channel
        // being colored shows the color held, from the start, even before a color is picked.
        if (_shown.Count == 0) return;
        foreach (var place in PaletteNoteScatter.Layout(width, rows * NoteLaneRowHeight, NoteLaneRowHeight, ScatterSeed))
        {
            var patch = _shown[place.Index % _shown.Count];
            bool being = patch.IsBeingColored;
            var note = new System.Windows.Shapes.Rectangle
            {
                Width = place.Width,
                Height = NoteLaneRowHeight,
                Fill = new SolidColorBrush(being ? SelectedColor : patch.Color),
                ToolTip = being
                    ? (patch.Name.Length > 0 ? $"{patch.Name}: the channel being colored" : "The color being set")
                    : $"{patch.Name}: click to start from its color",
                Cursor = being ? null : Cursors.Hand,
            };
            Canvas.SetLeft(note, place.Left);
            Canvas.SetTop(note, (rows - 1 - place.RowFromBottom) * NoteLaneRowHeight);
            if (!being)
            {
                var p = patch;
                note.MouseLeftButtonDown += (_, e) => { TakePatchColor(p); e.Handled = true; };
            }
            LaneBackground.Children.Add(note);
            _drawnNotes.Add((place, patch));
        }
    }

    // ── The disk and band, drawn once ────────────────────────────────────────

    /// <summary>Draws the disk and the band into one bitmap at the screen's own pixel size.</summary>
    private void DrawWheel()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        double scale = Math.Max(1.0, dpi.DpiScaleX);
        int size = (int)Math.Round(WheelCanvas.Width * scale);
        var bitmap = new WriteableBitmap(size, size, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32, null);
        var pixels = new byte[size * size * 4];

        double c = size / 2.0;
        double disk = DiskRadius * scale, inner = BandInner * scale, outer = BandOuter * scale;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double dx = x + 0.5 - c, dy = y + 0.5 - c;
                double d = Math.Sqrt(dx * dx + dy * dy);
                double alpha;
                RgbColor color;
                if (d <= disk + 1)
                {
                    alpha = Math.Clamp(disk - d + 0.5, 0, 1);
                    color = ColorWheel.Compose(ColorWheel.AngleOf(dx, dy), Math.Min(1.0, d / disk), 1.0);
                }
                else if (d >= inner - 1 && d <= outer + 1)
                {
                    alpha = Math.Clamp(Math.Min(d - inner + 0.5, outer - d + 0.5), 0, 1);
                    byte g = (byte)Math.Round(255.0 * ColorWheel.BrightnessAt(ColorWheel.AngleOf(dx, dy)));
                    color = new RgbColor(g, g, g);
                }
                else continue;

                int at = (y * size + x) * 4;
                pixels[at] = (byte)Math.Round(color.B * alpha);
                pixels[at + 1] = (byte)Math.Round(color.G * alpha);
                pixels[at + 2] = (byte)Math.Round(color.R * alpha);
                pixels[at + 3] = (byte)Math.Round(255 * alpha);
            }
        }
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
        WheelImage.Source = bitmap;
    }

    // ── Mouse ────────────────────────────────────────────────────────────────

    private void WheelCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(WheelCanvas);
        double dx = p.X - Center, dy = p.Y - Center;
        double d = Math.Sqrt(dx * dx + dy * dy);
        if (d <= DiskRadius + 2) _drag = Drag.Disk;
        else if (d >= BandInner - 6 && d <= BandOuter + 6) _drag = Drag.Band;
        else return;
        WheelCanvas.CaptureMouse();
        PickAt(p);
        e.Handled = true;
    }

    private void WheelCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_drag == Drag.None || e.LeftButton != MouseButtonState.Pressed) return;
        PickAt(e.GetPosition(WheelCanvas));
    }

    private void WheelCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag == Drag.None) return;
        _drag = Drag.None;
        WheelCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void WheelCanvas_LostMouseCapture(object sender, MouseEventArgs e) => _drag = Drag.None;

    private void PickAt(Point p)
    {
        double dx = p.X - Center, dy = p.Y - Center;
        double angle = ColorWheel.AngleOf(dx, dy);
        if (_drag == Drag.Disk)
            PickOnDisk(angle, Math.Sqrt(dx * dx + dy * dy) / DiskRadius);
        else if (_drag == Drag.Band)
            PickOnBand(angle);
    }

    // ── OK / Cancel ──────────────────────────────────────────────────────────

    private void OkButton_Click(object sender, RoutedEventArgs e) => Accept();

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Cancel();

    /// <summary>OK, from the button or the chrome's check: the color held is the answer.</summary>
    protected override void Accept()
    {
        var rgb = ColorWheel.Compose(_hue, _saturation, _brightness);
        SelectedColor = Color.FromRgb(rgb.R, rgb.G, rgb.B);
        base.Accept();
    }

    /// <summary>The chrome "?" opens the color window's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("channel-color", this);
}
