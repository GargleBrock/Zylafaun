using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>A view where Space plays and stops while the pointer is over its music (D498, D562, D579).</summary>
    internal interface IPlaysUnderPointer
    {
        /// <summary>True when Space, with the pointer over <paramref name="over"/>, is this view's play and stop.</summary>
        bool PlaysAt(DependencyObject over);

        void PlayOrStop();
    }

    /// <summary>A surface whose pointer says whether a Ctrl+click there writes a note (D579).</summary>
    internal interface IShowsCreatePointer
    {
        /// <summary>Ctrl went down or came up with the pointer standing here.</summary>
        void RefreshPointer();
    }

    /// <summary>
    /// D579 (his words 2026-12-13: "Whenever the mouse cursor is in the piano roll and the
    /// spacebar is pressed, play should begin. The mouse cursor in the notation window should
    /// perform the same."): Space and Ctrl answered by what is under the POINTER, whichever of
    /// the program's windows has the keyboard. Before it the roll heard Space only from the main
    /// window, and the Notation only from its own: after a click on the transport, the keypad or
    /// the Event Data window, Space over the lanes did nothing.
    ///
    /// <para>One class handler on <see cref="Window"/>, as <see cref="KeypadShortcut"/> has for
    /// the keypad's keys. A press in a menu or a drop list that is open never comes here (those
    /// are not windows) and keeps its own meaning.</para>
    /// </summary>
    internal static class PointerPlaceKeys
    {
        private static bool _registered;

        /// <summary>Wires the two keys for the whole program. Called from App.OnStartup; a second call does nothing.</summary>
        internal static void Register()
        {
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent,
                new KeyEventHandler(OnKeyDown), handledEventsToo: true);
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyUpEvent,
                new KeyEventHandler(OnKeyUp), handledEventsToo: true);
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.LeftCtrl or Key.RightCtrl)
            {
                if (!e.IsRepeat) RefreshUnderPointer();
                return;
            }
            if (e.Key != Key.Space || e.Handled) return;
            if (PlayerAt(UnderPointer) is not { } player) return;
            if (KeepsItsSpace(sender as Window, Window.GetWindow((DependencyObject)player),
                    Keyboard.FocusedElement, ComponentDispatcher.IsThreadModal)) return;
            e.Handled = true;
            // Space held down is one press, not play and stop over and over.
            if (!e.IsRepeat) player.PlayOrStop();
        }

        private static void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.LeftCtrl or Key.RightCtrl) RefreshUnderPointer();
        }

        private static DependencyObject? UnderPointer => Mouse.DirectlyOver as DependencyObject;

        /// <summary>The surface under the pointer, when it is one that shows Ctrl, shows its pointer anew.</summary>
        internal static void RefreshUnderPointer() => Above<IShowsCreatePointer>(UnderPointer)?.RefreshPointer();

        /// <summary>The view whose play and stop Space is with the pointer over <paramref name="over"/>; null where Space is not one.</summary>
        internal static IPlaysUnderPointer? PlayerAt(DependencyObject? over)
            => over != null && Above<IPlaysUnderPointer>(over) is { } player && player.PlaysAt(over) ? player : null;

        /// <summary>
        /// Space stays with the window that has the keyboard when that is another window than the
        /// music's and either text is being typed in it or it must be answered before anything
        /// else can be done. In the music's own window a text box does not keep it (D498).
        /// </summary>
        internal static bool KeepsItsSpace(Window? keyboardWindow, Window? musicWindow, IInputElement? focused, bool modal)
        {
            if (ReferenceEquals(keyboardWindow, musicWindow)) return false;
            return modal || focused is TextBoxBase or PasswordBox || focused is ComboBox { IsEditable: true };
        }

        private static T? Above<T>(DependencyObject? node) where T : class
        {
            for (; node != null; node = ParentOf(node))
                if (node is T found) return found;
            return null;
        }

        private static DependencyObject? ParentOf(DependencyObject node)
            => (node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null)
               ?? LogicalTreeHelper.GetParent(node);

        /// <summary>True when <paramref name="node"/> is <paramref name="ancestor"/> or stands inside it.</summary>
        internal static bool IsWithin(DependencyObject? node, DependencyObject? ancestor)
        {
            if (ancestor == null) return false;
            for (; node != null; node = ParentOf(node))
                if (ReferenceEquals(node, ancestor)) return true;
            return false;
        }
    }
}
