using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Holds a control's Width at the width of the WIDEST label it can show, so it
    /// never resizes when its label changes. Attach it to any
    /// <see cref="ContentControl"/> whose content alternates between two strings:
    ///
    /// <code>
    /// controls:WidestLabelWidth.FirstLabel="engage preferences"
    /// controls:WidestLabelWidth.SecondLabel="Preferences Engaged"
    /// </code>
    ///
    /// Both must be set; setting one alone does nothing, since the point is to
    /// compare them. The labels are DECLARED here rather than read off the control,
    /// because only the view knows what the label it is not currently showing will
    /// say.
    ///
    /// This carries no look and belongs to no style. It was part of
    /// <see cref="SplitBorderToggle"/> until 2026-08-03, which read wrongly once a
    /// button could keep the width behavior while wearing a different style — his
    /// words, "they are named for a style that button no longer wears".
    /// </summary>
    public static class WidestLabelWidth
    {
        /// <summary>One of the two labels the control alternates between.</summary>
        public static readonly DependencyProperty FirstLabelProperty =
            DependencyProperty.RegisterAttached(
                "FirstLabel",
                typeof(string),
                typeof(WidestLabelWidth),
                new FrameworkPropertyMetadata(null, OnLabelChanged));

        public static string? GetFirstLabel(DependencyObject element)
            => (string?)element.GetValue(FirstLabelProperty);

        public static void SetFirstLabel(DependencyObject element, string? value)
            => element.SetValue(FirstLabelProperty, value);

        /// <summary>The other of the two labels the control alternates between.</summary>
        public static readonly DependencyProperty SecondLabelProperty =
            DependencyProperty.RegisterAttached(
                "SecondLabel",
                typeof(string),
                typeof(WidestLabelWidth),
                new FrameworkPropertyMetadata(null, OnLabelChanged));

        public static string? GetSecondLabel(DependencyObject element)
            => (string?)element.GetValue(SecondLabelProperty);

        public static void SetSecondLabel(DependencyObject element, string? value)
            => element.SetValue(SecondLabelProperty, value);

        private static void OnLabelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not ContentControl control) return;

            if (control.IsLoaded) FixWidthToTheWidestLabel(control);
            else control.Loaded += OnControlLoaded;
        }

        private static void OnControlLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not ContentControl control) return;
            control.Loaded -= OnControlLoaded;

            // Posted at Loaded priority rather than measured here and now: at the
            // moment Loaded fires the template may not yet have produced the
            // content presenter that has to be measured.
            control.Dispatcher.BeginInvoke(
                DispatcherPriority.Loaded,
                new Action(() => FixWidthToTheWidestLabel(control)));
        }

        /// <summary>
        /// Measures the control once with each of its two labels and fixes its Width
        /// at the wider result. Measuring the WHOLE control, rather than the text
        /// alone, takes its padding, its outline and anything else its template draws
        /// into account without repeating that template's arithmetic here.
        /// </summary>
        private static void FixWidthToTheWidestLabel(ContentControl control)
        {
            string? first = GetFirstLabel(control);
            string? second = GetSecondLabel(control);
            if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second)) return;

            object? shown = control.Content;
            control.Width = double.NaN;

            double widest = 0;
            foreach (string label in new[] { first, second })
            {
                control.Content = label;

                // The content presenter only takes the new label on a layout pass.
                // Measuring straight after the assignment measures the label that was
                // there BEFORE, so both rounds returned the same width and a control
                // whose two labels differ much in length came out at the wrong one and
                // clipped. UpdateLayout puts the new label in place first, so each
                // round measures the label it is asking about.
                control.UpdateLayout();
                control.InvalidateMeasure();
                control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                widest = Math.Max(widest, control.DesiredSize.Width);
            }

            control.Content = shown;
            control.InvalidateMeasure();
            if (widest > 0) control.Width = widest;
        }
    }
}
