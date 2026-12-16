using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One glyph laid out by its INK rather than its line box (his report 2026-11-03: the "?"
    /// in the title bar of the keypads and of every dialog is not centered in its button).
    /// A TextBlock's box is the font's whole line, and the space above a capital is wider than
    /// the space below the baseline, so a centered TextBlock leaves the ink low: measured at his
    /// 225% in the 16x16 chrome box, the "?" sat 2 screen pixels low and the ⊝ 4. This element
    /// measures to the glyph's drawn outline, so Center alignment centers what is seen.
    /// Font properties inherit as a TextBlock's do; a missing glyph falls back as text does.
    /// </summary>
    public sealed class CenteredGlyph : FrameworkElement
    {
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register(
                nameof(Text), typeof(string), typeof(CenteredGlyph),
                new FrameworkPropertyMetadata(string.Empty,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        private const FrameworkPropertyMetadataOptions InheritsAndMeasures =
            FrameworkPropertyMetadataOptions.Inherits
            | FrameworkPropertyMetadataOptions.AffectsMeasure
            | FrameworkPropertyMetadataOptions.AffectsRender;

        public static readonly DependencyProperty FontFamilyProperty =
            TextElement.FontFamilyProperty.AddOwner(typeof(CenteredGlyph),
                new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, InheritsAndMeasures));

        public static readonly DependencyProperty FontSizeProperty =
            TextElement.FontSizeProperty.AddOwner(typeof(CenteredGlyph),
                new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, InheritsAndMeasures));

        public static readonly DependencyProperty FontWeightProperty =
            TextElement.FontWeightProperty.AddOwner(typeof(CenteredGlyph),
                new FrameworkPropertyMetadata(FontWeights.Normal, InheritsAndMeasures));

        public static readonly DependencyProperty ForegroundProperty =
            TextElement.ForegroundProperty.AddOwner(typeof(CenteredGlyph),
                new FrameworkPropertyMetadata(SystemColors.ControlTextBrush,
                    FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public FontFamily FontFamily
        {
            get => (FontFamily)GetValue(FontFamilyProperty);
            set => SetValue(FontFamilyProperty, value);
        }

        public double FontSize
        {
            get => (double)GetValue(FontSizeProperty);
            set => SetValue(FontSizeProperty, value);
        }

        public FontWeight FontWeight
        {
            get => (FontWeight)GetValue(FontWeightProperty);
            set => SetValue(FontWeightProperty, value);
        }

        public Brush Foreground
        {
            get => (Brush)GetValue(ForegroundProperty);
            set => SetValue(ForegroundProperty, value);
        }

        // The glyph's outline, moved so its ink box starts at (0,0). Drawn as a shape, not as
        // text: text snaps its baseline to a whole screen pixel, which put the dialog's ⊝ a
        // pixel off the box it was measured by.
        private Geometry? _outline;

        protected override Size MeasureOverride(Size availableSize)
        {
            _outline = null;
            if (string.IsNullOrEmpty(Text)) return new Size(0, 0);

            var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeight, FontStretches.Normal);
            var formatted = new FormattedText(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                typeface, FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var outline = formatted.BuildGeometry(new Point(0, 0));
            var ink = outline.Bounds;
            if (ink.IsEmpty) return new Size(0, 0);
            outline.Transform = new TranslateTransform(-ink.Left, -ink.Top);
            outline.Freeze();
            _outline = outline;
            return ink.Size;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (_outline != null) drawingContext.DrawGeometry(Foreground, null, _outline);
        }
    }
}
