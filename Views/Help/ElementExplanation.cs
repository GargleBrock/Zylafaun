using System.Windows;

namespace Zylafaun.Views.Help
{
    /// <summary>
    /// Attached properties that let any element inside a <see cref="Controls.DropdownBar"/>
    /// drawer carry its own help text, written in the XAML directly on the element it
    /// explains. The bar's "?" button assembles these live from the drawer's tree
    /// (<see cref="DrawerHelpBuilder"/>), so the list of explained controls always matches
    /// the controls actually present: a deleted control's entry disappears with it, and a
    /// new interactive control with no explanation shows up as "no explanation written yet".
    ///
    /// Usage: <c>help:ElementExplanation.Label="Mode selector"</c> (short name shown bold)
    /// and <c>help:ElementExplanation.Text="..."</c> (what the control does). An explanation
    /// set on a panel covers every element inside it, so a row of related controls can be
    /// explained once at the row level.
    /// </summary>
    public static class ElementExplanation
    {
        /// <summary>Short name for the element, rendered bold before the text. Optional.</summary>
        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.RegisterAttached("Label", typeof(string), typeof(ElementExplanation),
                new PropertyMetadata(string.Empty));

        public static string GetLabel(DependencyObject element) => (string)element.GetValue(LabelProperty);
        public static void SetLabel(DependencyObject element, string value) => element.SetValue(LabelProperty, value);

        /// <summary>What the element does, in plain language. Setting this marks the element
        /// (and everything inside it) as explained.</summary>
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.RegisterAttached("Text", typeof(string), typeof(ElementExplanation),
                new PropertyMetadata(string.Empty));

        public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);
        public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);
    }
}
