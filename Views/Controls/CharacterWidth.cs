using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Holds a text box's Width at room for a given number of characters, in its own
    /// font:
    ///
    /// <code>
    /// controls:CharacterWidth.Count="30"
    /// </code>
    ///
    /// His order 2026-12-06 (D531 sixth amendment): the attribute editor's Name box and
    /// Sememe box each "long enough to hold 30 characters". A character is counted as
    /// the width of the digit zero, as the web's "ch" unit counts it: in the house font
    /// that is a little wider than the average letter of a name, so thirty characters of
    /// ordinary words fit with room left over. The box's padding and border are added.
    /// Measured when the box is loaded, so its font is the one it is drawn in.
    /// </summary>
    public static class CharacterWidth
    {
        /// <summary>How many characters the box is to hold.</summary>
        public static readonly DependencyProperty CountProperty =
            DependencyProperty.RegisterAttached(
                "Count",
                typeof(int),
                typeof(CharacterWidth),
                new FrameworkPropertyMetadata(0, OnCountChanged));

        public static int GetCount(DependencyObject element)
            => (int)element.GetValue(CountProperty);

        public static void SetCount(DependencyObject element, int value)
            => element.SetValue(CountProperty, value);

        private static void OnCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Control box) return;
            if (box.IsLoaded) FixWidth(box);
            else box.Loaded += OnLoaded;
        }

        private static void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not Control box) return;
            box.Loaded -= OnLoaded;
            FixWidth(box);
        }

        /// <summary>The width that holds <paramref name="count"/> characters of this
        /// box's font, with its padding and border.</summary>
        public static double For(Control box, int count)
        {
            var text = new FormattedText(
                "0",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(box.FontFamily, box.FontStyle, box.FontWeight, box.FontStretch),
                box.FontSize,
                Brushes.Black,
                VisualTreeHelper.GetDpi(box).PixelsPerDip);
            double chrome = box.Padding.Left + box.Padding.Right
                            + box.BorderThickness.Left + box.BorderThickness.Right
                            // The text box's own inner margin around its text.
                            + 4;
            return Math.Ceiling(count * text.WidthIncludingTrailingWhitespace + chrome);
        }

        private static void FixWidth(Control box)
        {
            int count = GetCount(box);
            if (count > 0) box.Width = For(box, count);
        }
    }
}
