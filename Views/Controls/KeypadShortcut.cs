using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The keyboard's route to the keypad, for every surface that can use one — his ruling
    /// D175 (2026-08-15): "Whenever we are in a dialog or a window or a control, that can use
    /// the keypad, the k key should open the keypad," and, the same day, that the palette
    /// letters and the numpad keys are "answered anywhere in the window that has a keypad,
    /// rather than only when the focus happens to be in the piano roll."
    ///
    /// <para><b>`k` opens the pad, and closes it when it is open (D541 fourth amendment).
    /// `N`, `R`, `A`, `C`, `M` switch its palette (D382). The numpad keys
    /// press its keys.</b> All of them from anywhere in a window that has a keypad.</para>
    ///
    /// <para><b>One registration, every window.</b> <see cref="Register"/> puts a class
    /// handler on <see cref="Window"/> itself, so the key is answered in the main window and
    /// in every dialog alike without any of them being changed. What decides whether the
    /// press does anything is not a list of windows but whether an <see cref="IKeypadHost"/>
    /// can be found from where the keyboard is — which is the qualifier in his ruling, "that
    /// can use the keypad."</para>
    ///
    /// <para><b>Where it looks, in order:</b> up the visual tree from the focused element,
    /// so a control nested inside a host answers with ITS host; then down the window's own
    /// tree for a visible host, so a press with focus anywhere in a window that holds one
    /// still opens it. Nothing beyond that window — a dialog with no keypad of its own does
    /// nothing, rather than reaching behind itself into another window.</para>
    /// </summary>
    public static class KeypadShortcut
    {
        private static bool _registered;

        /// <summary>
        /// Wires the key for the whole application. Called once from App.OnStartup; calling
        /// it again does nothing.
        /// </summary>
        public static void Register()
        {
            if (_registered) return;
            _registered = true;

            EventManager.RegisterClassHandler(
                typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnWindowPreviewKeyDown));
        }

        private static void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled) return;
            // A modifier means the press belongs to something else (Ctrl+K, Ctrl+R and the
            // like — Ctrl+R toggles the piano roll's mode and must keep doing so).
            if (Keyboard.Modifiers != ModifierKeys.None) return;

            bool opens = e.Key == Key.K;
            // D541 second amendment: J and L open the piano roll keypad's circular menus.
            bool menuLetter = e.Key is Key.J or Key.L;
            var keypadKey = opens || menuLetter ? null : MapToKeypadKey(e.Key);
            if (!opens && !menuLetter && keypadKey == null) return;

            var focused = Keyboard.FocusedElement;
            // These are letters and digits: where they must type, they type.
            if (IsTextEntry(focused)) return;

            var (host, focusIsInsideHost) = FindHost(focused as DependencyObject, sender as Window);
            if (host == null || !host.IsKeypadAvailable) return;

            if (menuLetter)
            {
                if (host.TryOpenKeypadMenu(e.Key)) e.Handled = true;
                return;
            }

            if (opens)
            {
                // D541 fourth amendment (2026-11-24): K closes an open keypad, as its lit
                // button does; a shut one it opens, as D175 has it.
                if (host.IsKeypadOpen) host.CloseKeypad();
                else host.OpenKeypad();
                e.Handled = true;
                return;
            }

            // Enter is the one key here that already means "press what is focused" all over
            // Windows, and his standing rule is that a bare Enter must never act on its own.
            // So it is NOT widened the way the rest are. It reaches the keypad on exactly the
            // two terms where it plainly belongs to the pad: the focus is inside the host
            // itself, which is what it has always done, or the pad is on screen. And never
            // while a button-like control holds the focus, which Enter would be pressing.
            if (keypadKey == KeypadKey.Enter)
            {
                if (IsPressableByEnter(focused)) return;
                if (!focusIsInsideHost && !host.IsKeypadOpen) return;
            }

            if (host.TryExecuteKeypadKey(keypadKey!.Value))
                e.Handled = true;
        }

        /// <summary>
        /// The physical key to keypad key mapping, shared by every host (D175 second part).
        /// It lived in PianoRollView until 2026-08-15, where it could only be reached while
        /// the keyboard focus was inside the roll — the whole reason his presses did nothing
        /// when he was working anywhere else in the window.
        ///
        /// <para>The NUMBER ROW is deliberately not here, only the numpad: the row's digits
        /// are ordinary typing keys and taking them would swallow input all over the app.</para>
        /// </summary>
        private static KeypadKey? MapToKeypadKey(Key key) => key switch
        {
            Key.NumLock => KeypadKey.NumLock,
            Key.Divide => KeypadKey.Divide,
            Key.Multiply => KeypadKey.Multiply,
            Key.Subtract => KeypadKey.Subtract,
            Key.Add => KeypadKey.Add,
            Key.NumPad0 => KeypadKey.Num0,
            Key.NumPad1 => KeypadKey.Num1,
            Key.NumPad2 => KeypadKey.Num2,
            Key.NumPad3 => KeypadKey.Num3,
            Key.NumPad4 => KeypadKey.Num4,
            Key.NumPad5 => KeypadKey.Num5,
            Key.Clear => KeypadKey.Num5,           // NumPad5 with NumLock off
            Key.NumPad6 => KeypadKey.Num6,
            Key.NumPad7 => KeypadKey.Num7,
            Key.NumPad8 => KeypadKey.Num8,
            Key.NumPad9 => KeypadKey.Num9,
            Key.Decimal => KeypadKey.Decimal,
            Key.Enter => KeypadKey.Enter,
            // The palette letters, D382 first amendment (2026-10-19): N R A C M. A and C
            // replaced U and H that day, and M is new; A went with the Artifacts page (D380
            // first amendment, 2026-11-03), whose keys R's palette carries again, and came
            // back the same day for the Articulations page (D431). LetterOf is the
            // same table read the other way, for the title bar's buttons.
            Key.N => KeypadKey.FuncN,
            Key.R => KeypadKey.FuncR,
            Key.A => KeypadKey.FuncA,
            Key.C => KeypadKey.FuncH,
            Key.M => KeypadKey.FuncM,
            Key.P => KeypadKey.FuncP,   // the Pitches page (D555, 2026-11-28)
            _ => null
        };

        /// <summary>
        /// The letter each palette key answers to on the keyboard and shows on its title-bar
        /// button (D382 first amendment, his words 2026-10-19: "the keypad has five note
        /// modes. They are N for notes, R for rests, A for artifacts, C for chords and M for
        /// MIDI record"; A and its page removed by D380 first amendment, 2026-11-03, and A
        /// given to the Articulations page by D431 the same day). Empty for a key
        /// that is not a palette.
        /// </summary>
        public static string LetterOf(KeypadKey palette) => palette switch
        {
            KeypadKey.FuncN => "N",
            KeypadKey.FuncR => "R",
            KeypadKey.FuncA => "A",
            KeypadKey.FuncH => "C",
            KeypadKey.FuncM => "M",
            KeypadKey.FuncP => "P",   // D555: "Add the letter option P, Pitches, to the keypad's Title Bar Menu."
            _ => string.Empty
        };

        /// <summary>
        /// Whether Enter on this element would press something — a button, a menu item, a
        /// list row. Those keep Enter; the keypad does not take it from them.
        /// </summary>
        private static bool IsPressableByEnter(IInputElement? focused) => focused switch
        {
            ButtonBase => true,
            MenuItem => true,
            ListBoxItem => true,
            TreeViewItem => true,
            _ => false
        };

        /// <summary>
        /// Whether the keyboard is in a control where a letter key must produce the letter.
        /// A read-only text box is included: it still takes selection and caret keys, and
        /// swallowing its input would be as wrong there as in an editable one.
        /// </summary>
        internal static bool IsTextEntry(IInputElement? focused) => focused switch
        {
            TextBoxBase => true,
            PasswordBox => true,
            ComboBox { IsEditable: true } => true,
            _ => false
        };

        /// <summary>
        /// The keypad host governing a press, and whether the keyboard was already inside
        /// it: the nearest host at or above the focused element, otherwise a visible one
        /// anywhere in the window that received the key. The second value is what lets Enter
        /// keep the behavior it has always had inside a host without being widened past it.
        /// </summary>
        internal static (IKeypadHost? Host, bool FocusIsInside) FindHost(DependencyObject? focused, Window? window)
        {
            for (var node = focused; node != null; node = ParentOf(node))
            {
                if (node is IKeypadHost host && host.IsKeypadAvailable) return (host, true);
            }

            return (window == null
                ? null
                : FirstHostIn(window, new HashSet<DependencyObject>(ReferenceEqualityComparer.Instance)), false);
        }

        /// <summary>Visual parent where there is one, logical parent otherwise — a popup's
        /// content sits in its own visual tree and is reached only through the logical link.</summary>
        private static DependencyObject? ParentOf(DependencyObject node)
        {
            if (node is Visual or System.Windows.Media.Media3D.Visual3D)
            {
                var visualParent = VisualTreeHelper.GetParent(node);
                if (visualParent != null) return visualParent;
            }
            return LogicalTreeHelper.GetParent(node);
        }

        private static IKeypadHost? FirstHostIn(DependencyObject? root, HashSet<DependencyObject> visited)
        {
            if (root is null) return null;

            // Each element once. Most elements are BOTH a visual and a logical child of the
            // one above them (a Border's Child, a panel's children), so walking both lists
            // without this went down every element twice per level: the work doubled at
            // each level, and a key press in a deep window with no host on screen never
            // finished. His copy froze for good that way on 2026-11-25 as he closed it
            // (the Sketch in front; the UI thread spinning here, ~45 levels deep).
            if (!visited.Add(root)) return null;

            if (root is IKeypadHost host
                && host.IsKeypadAvailable
                && (root is not UIElement element || element.IsVisible))
            {
                return host;
            }

            // ONLY a Visual or Visual3D may be asked for visual children.
            // VisualTreeHelper.GetChildrenCount THROWS on anything else, and the
            // logical walk below reaches plenty of anything else — a TextBlock's
            // inline Run is a DependencyObject and a logical child but is not a
            // Visual. Without this guard a key press anywhere in a window holding
            // formatted text raised an unhandled InvalidOperationException,
            // "'System.Windows.Documents.Run' is not a Visual or Visual3D", and
            // took the program down (seen 2026-08-16 19:37). ParentOf above
            // carries the same guard going UP the tree; it was missing here.
            // A visual child CAN be null: a Viewbox whose Child was set and then set
            // back to null keeps one empty slot in its inner container visual (the
            // Palette Creation Studio's preview area after Save empties it). Walking
            // into that slot asked a null for its logical children and took the
            // program down with an ArgumentNullException (seen 2026-10-23 21:53,
            // palette thread). The slot is stepped over; a null root answers null.
            if (root is Visual or System.Windows.Media.Media3D.Visual3D)
            {
                int count = VisualTreeHelper.GetChildrenCount(root);
                for (int i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(root, i);
                    if (child is null) continue;

                    var found = FirstHostIn(child, visited);
                    if (found != null) return found;
                }
            }

            // A host reached only logically (inside a popup, a content presenter that has
            // not realized its visual child yet) is still a host.
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                var found = FirstHostIn(child, visited);
                if (found != null) return found;
            }

            return null;
        }
    }
}
