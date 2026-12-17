using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D384 ninth amendment (his order 2026-12-16: "make Control-C copy and Control-V paste
    /// operate that way on box-selected notes"): Ctrl+C and Ctrl+V in the piano roll, heard
    /// from the window as <see cref="PointerPlaceKeys"/> hears Space, so they work while the
    /// pointer is over the lanes whatever has the keyboard in the window. Until then Ctrl+C was
    /// heard only while the keyboard was inside the roll, and his first try of the copy box's
    /// eighth amendment raised nothing (his report the same evening, "No gray box appears").
    ///
    /// <para>The roll answers when the keyboard is inside it, or when the pointer is over its
    /// lanes and the keyboard is not where these keys have a meaning of their own: a text box
    /// (Ctrl+C copies the text), or a list (it copies its rows). A dialog that must be answered
    /// first keeps them too.</para>
    /// </summary>
    internal static class RollCopyKeys
    {
        private static bool _registered;

        /// <summary>Wires the two keys for the whole program. Called from App.OnStartup; a second call does nothing.</summary>
        internal static void Register()
        {
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKeyDown));
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key is not (Key.C or Key.V) || Keyboard.Modifiers != ModifierKeys.Control) return;
            var focused = Keyboard.FocusedElement;
            var over = Mouse.DirectlyOver as DependencyObject;
            var rollWithKeyboard = Above<PianoRollView>(focused as DependencyObject);
            var rollUnderPointer = PointerPlaceKeys.PlayerAt(over) as PianoRollView;
            string key = e.Key == Key.C ? "Ctrl+C" : "Ctrl+V";

            if (KeepsTheKey(focused, ComponentDispatcher.IsThreadModal))
            {
                Trace($"{key}: left to {Describe(focused)}");
                return;
            }
            var roll = rollWithKeyboard ?? rollUnderPointer;
            if (roll == null)
            {
                Trace($"{key}: no piano roll has the keyboard ({Describe(focused)}) or the pointer");
                return;
            }
            bool done = e.Key == Key.C ? roll.CopySelectionByKey() : roll.PasteCopyByKey();
            Trace($"{key}: keyboard on {Describe(focused)}, in the roll: {rollWithKeyboard != null}, " +
                  $"pointer over its lanes: {rollUnderPointer != null}; {roll.DescribeCopyState()}; done: {done}");
            if (done) e.Handled = true;
        }

        /// <summary>True where Ctrl+C and Ctrl+V keep a meaning of their own: typing, a list, a dialog to be answered first.</summary>
        internal static bool KeepsTheKey(IInputElement? focused, bool modal)
            => modal
               || focused is TextBoxBase or PasswordBox
               || focused is ComboBox { IsEditable: true }
               || (focused is DependencyObject node && Above<ListBox>(node) is not null)
               || (focused is DependencyObject n2 && Above<DataGrid>(n2) is not null)
               || (focused is DependencyObject n3 && Above<TreeView>(n3) is not null);

        /// <summary>
        /// TEMPORARY (2026-12-16, his report "No gray box appears"): each Ctrl+C and Ctrl+V goes
        /// to startup-log.txt as a [COPYBOX] line, naming where the keyboard was and what the
        /// roll held. Remove with the copy box's other [COPYBOX] lines once it is confirmed.
        /// </summary>
        private static void Trace(string message) => Zylafaun.Diagnostics.StartupLogger.Log("[COPYBOX] " + message);

        private static string Describe(IInputElement? element) => element switch
        {
            null => "nothing",
            FrameworkElement { Name.Length: > 0 } fe => $"{fe.GetType().Name} '{fe.Name}'",
            _ => element.GetType().Name,
        };

        private static T? Above<T>(DependencyObject? node) where T : DependencyObject
        {
            for (; node != null; node = (node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node))
                if (node is T found) return found;
            return null;
        }
    }
}
