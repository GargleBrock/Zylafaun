using System.Windows;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Which of a two-state button's two states is showing. The state decides
    /// which edge of the outline is lit and which way the arrow glyph points:
    /// Initial = top edge lit, glyph ⇅; Alternate = bottom edge lit, glyph ⇵.
    /// The glyph stays at the LEFT of the label in both states (his amendment
    /// of 2026-07-29); only its direction changes.
    /// </summary>
    public enum SplitBorderToggleState
    {
        Initial,
        Alternate
    }

    /// <summary>
    /// Attached state for the two split-border toggle styles (ruling D46): a
    /// text-labeled button with exactly two states, where the state is shown by
    /// one lit edge of an otherwise gray 1px outline and by which end of the
    /// label carries the arrow glyph. The style draws the edge and the glyph
    /// from the same state, so the two can never disagree.
    ///
    /// Two styles use this, one per kind of button:
    /// - SplitBorderToggleButton (a Button, no checked state of its own) reads
    ///   State, which the owning view sets when it switches state.
    /// - SplitBorderCheckedToggleButton (a ToggleButton) reads IsChecked, and
    ///   reads InitialStateIsChecked to know which IsChecked value is the
    ///   button's initial state.
    /// </summary>
    public static class SplitBorderToggle
    {
        /// <summary>
        /// Which state the button is showing. Set by the owning view on a plain
        /// Button; ignored by the ToggleButton style, which works the state out
        /// from IsChecked instead.
        /// </summary>
        public static readonly DependencyProperty StateProperty =
            DependencyProperty.RegisterAttached(
                "State",
                typeof(SplitBorderToggleState),
                typeof(SplitBorderToggle),
                new FrameworkPropertyMetadata(SplitBorderToggleState.Initial));

        public static SplitBorderToggleState GetState(DependencyObject element)
            => (SplitBorderToggleState)element.GetValue(StateProperty);

        public static void SetState(DependencyObject element, SplitBorderToggleState value)
            => element.SetValue(StateProperty, value);

        /// <summary>
        /// True when the CHECKED state is the ToggleButton's initial state.
        /// False (the usual case, and the default) when the button starts
        /// unchecked. This is what tells the style which of the two IsChecked
        /// values to draw as Initial; set it from the control's startup value,
        /// not from taste.
        /// </summary>
        public static readonly DependencyProperty InitialStateIsCheckedProperty =
            DependencyProperty.RegisterAttached(
                "InitialStateIsChecked",
                typeof(bool),
                typeof(SplitBorderToggle),
                new FrameworkPropertyMetadata(false));

        public static bool GetInitialStateIsChecked(DependencyObject element)
            => (bool)element.GetValue(InitialStateIsCheckedProperty);

        public static void SetInitialStateIsChecked(DependencyObject element, bool value)
            => element.SetValue(InitialStateIsCheckedProperty, value);

        // The fixed-width mechanism that used to live here — the InitialLabel and
        // AlternateLabel attached properties, which hold a button's width at its
        // widest label so it does not resize when clicked — moved out on
        // 2026-08-03 to WidestLabelWidth. It carries no look and is wanted by
        // buttons that do NOT wear the split-border style, so a name tying it to
        // this one was wrong.
    }
}
