using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A surface that hosts the keypad. Implemented by any control, window or dialog that
    /// can put a <see cref="KeypadControl"/> on screen.
    ///
    /// <para>This interface is what makes ruling D175 — "the `k` key opens the keypad, on
    /// every surface that can use one" — a rule rather than a list. <see cref="KeypadShortcut"/>
    /// answers the key press by looking for the nearest implementation of this interface
    /// from wherever the keyboard is; a surface that gains a keypad later answers `k` the
    /// moment it implements this, with nothing further to wire.</para>
    ///
    /// <para>The qualifier in his ruling is carried by <see cref="IsKeypadAvailable"/>: a
    /// window or dialog with no keypad does nothing on `k`.</para>
    /// </summary>
    public interface IKeypadHost
    {
        /// <summary>
        /// Whether this host can show a keypad right now. False when the parts that carry
        /// it are not built yet, or when the host is in a state that has no keypad.
        /// </summary>
        bool IsKeypadAvailable { get; }

        /// <summary>
        /// Puts the keypad on screen. A call made while the keypad is already open leaves it
        /// exactly where the user has it and does not close it; <see cref="KeypadShortcut"/>
        /// sends K to <see cref="CloseKeypad"/> instead when the pad is open (D541 fourth
        /// amendment).
        /// </summary>
        void OpenKeypad();

        /// <summary>
        /// D541 fourth amendment (his order 2026-11-24): "Hitting the K key while the keypad is
        /// open should close the keypad." Shuts the pad exactly as a click on the host's own
        /// keypad button does when it is lit — whatever that click ends with the pad (the
        /// piano roll's marker mode) ends here too, and whatever that click refuses (the
        /// Rhythm Studio's unsaved rhythm) is refused here too. Does nothing when shut.
        /// </summary>
        void CloseKeypad();

        /// <summary>
        /// Whether this host's keypad is on screen right now. Read for the one key that is
        /// routed only while the pad is showing — see <see cref="KeypadShortcut"/> on Enter.
        /// </summary>
        bool IsKeypadOpen { get; }

        /// <summary>
        /// Presses a key on this host's keypad, as though the on-screen key had been
        /// clicked. Returns whether the press was acted on, so the caller can leave a key
        /// this host's current palette does not carry to whatever else wants it.
        ///
        /// <para>D175 second part (his instruction 2026-08-15): the palette letters and the
        /// numpad keys are answered ANYWHERE in a window that has a keypad, not only where
        /// the keyboard focus happens to sit. Each host answers for its own palettes — the
        /// Rhythm Studio has no Chords or Artifacts palette, so `H` and `U` mean nothing
        /// there and it says so by returning false.</para>
        /// </summary>
        bool TryExecuteKeypadKey(KeypadKey key);

        /// <summary>
        /// The popup that carries this host's keypad. D392: <see cref="KeypadCoordinator"/>
        /// keeps one keypad on screen at a time and moves the new one to where the old one
        /// stood, so it needs the popup itself.
        /// </summary>
        System.Windows.Controls.Primitives.Popup? HostedKeypadPopup { get; }

        /// <summary>
        /// D392: another window's keypad is taking over. Shut this one without treating it
        /// as the user closing it — whatever the keypad carries (the piano roll's marker
        /// mode) is kept for when the user comes back.
        /// </summary>
        void SetKeypadAsideForHandoff();

        /// <summary>
        /// D541 second amendment (2026-11-22): a letter that opens one of this host's circular
        /// menus — in the piano roll, J the keypad's modes and L the entries of the drop list at
        /// the keypad's foot. Returns whether the letter was acted on; a host with no such menus
        /// keeps this default and the letter goes on to whatever else wants it. Since D541's
        /// fourth amendment (2026-11-24) a shut keypad is opened first, then the menu.
        /// </summary>
        bool TryOpenKeypadMenu(System.Windows.Input.Key key) => false;
    }
}
