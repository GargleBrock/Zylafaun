using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D603 (his order 2026-12-28: "Set the Z key up to turn HelpCards on and off."): Z alone does
    /// what the ⊝ button does, for the tab, dialog or keypad under the POINTER, since it is the
    /// pointer that brings a card. With the pointer outside the program's windows it is the one
    /// that has the keyboard.
    ///
    /// <para>One class handler on <see cref="Window"/>, as <see cref="KeypadShortcut"/> has for the
    /// keypad's letters. Ctrl+Z and Ctrl+Shift+Z stay undo and redo.</para>
    /// </summary>
    internal static class HelpCardsKey
    {
        private static bool _registered;

        /// <summary>Wires the key for the whole program. Called from App.OnStartup; a second call does nothing.</summary>
        internal static void Register()
        {
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKeyDown));
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key != Key.Z || Keyboard.Modifiers != ModifierKeys.None) return;
            var focused = Keyboard.FocusedElement;
            if (KeepsTheKey(focused)) return;
            e.Handled = true;
            // Z held down is one press, not on and off over and over.
            if (e.IsRepeat) return;
            if ((Mouse.DirectlyOver ?? focused ?? sender) is DependencyObject place) HelpCard.ToggleAt(place);
        }

        /// <summary>True where a Z is typed: a text box, a table's cell, and a list or menu that is open, which it searches.</summary>
        internal static bool KeepsTheKey(IInputElement? focused)
            => KeypadShortcut.IsTextEntry(focused)
               || focused is DataGridCell or ComboBoxItem or MenuItem or ComboBox { IsDropDownOpen: true };
    }
}
