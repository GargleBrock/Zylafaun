using System.Windows;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Attached property carrying the prompt text a combo box's closed display
    /// shows while it has no selection (ruling D60). The ChevronComboBox
    /// template draws it in the dim label gray. It is display only — never an
    /// entry in the drop list — and disappears the moment a selection exists.
    /// </summary>
    public static class ComboBoxPrompt
    {
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.RegisterAttached(
                "Text", typeof(string), typeof(ComboBoxPrompt),
                new PropertyMetadata(string.Empty));

        public static string GetText(DependencyObject obj) => (string)obj.GetValue(TextProperty);
        public static void SetText(DependencyObject obj, string value) => obj.SetValue(TextProperty, value);
    }
}
