using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D419 third amendment, item 7 (his report 2026-11-26): "when it first opens, if I've
    /// decided I didn't want to actually use it, I can't close it. It doesn't respond to the K
    /// key at that point." A Shift-click on the cursor's triangle opens the PIANO ROLL'S keypad
    /// near the press, but the keyboard stays in the Notation, and the K key looks for a keypad
    /// only in the window that has the keyboard (<see cref="KeypadShortcut"/>): the Notation had
    /// none, so K did nothing until a click put the keyboard back in the main window.
    ///
    /// <para>The Notation is therefore a keypad host for the piano roll's own keypad, which it
    /// has used since the Shift-click came: K opens and closes it here, J and L open its circular
    /// menus, the palette letters and the numpad keys reach it, all as anywhere in the main
    /// window (D175 second part). Enter reaches it only while the pad is on screen, so a bare
    /// Enter in the score never acts on its own. The keypad itself stays the roll's: this view
    /// is never registered with <see cref="KeypadCoordinator"/>, and while the roll is off
    /// screen the Notation offers no keypad, as the K key's own search requires a visible host.</para>
    /// </summary>
    public partial class NotationView : IKeypadHost
    {
        /// <summary>The keypad the Notation answers for: the main window's piano roll. Tests put
        /// a keypad of their own here; null means the piano roll.</summary>
        internal Func<IKeypadHost?>? RollKeypadSource { get; set; }

        private IKeypadHost? RollKeypad
        {
            get
            {
                try
                {
                    var roll = RollKeypadSource != null ? RollKeypadSource() : MainWindowOf()?.RollKeypadHost;
                    if (roll == null || !roll.IsKeypadAvailable) return null;
                    return roll is UIElement { IsVisible: false } ? null : roll;
                }
                catch { return null; }
            }
        }

        /// <inheritdoc/>
        public bool IsKeypadAvailable => RollKeypad != null;

        /// <inheritdoc/>
        public bool IsKeypadOpen => RollKeypad?.IsKeypadOpen == true;

        /// <inheritdoc/>
        public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => RollKeypad?.HostedKeypadPopup;

        /// <summary>K with the pad shut: the roll's keypad opens near the Notation's cursor
        /// triangle, where a Shift-click on the triangle opens it (the session's choice: near
        /// the hand rather than below the piano roll's keypad button in the main window); when
        /// the triangle is out of view, near the pointer if it is over the score, else at the
        /// score's top-left corner. Marker mode is not entered: K only shows the pad, as in
        /// the piano roll.</summary>
        public void OpenKeypad()
        {
            var roll = RollKeypad;
            if (roll == null || roll.IsKeypadOpen) return;
            try
            {
                if (roll is PianoRollView pianoRoll && KeypadPlaceOnScreen() is { } at)
                    pianoRoll.OpenKeypadNearScreenPoint(at);
                if (!roll.IsKeypadOpen) roll.OpenKeypad();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Opening the keypad from the Notation failed: " + ex.Message);
            }
        }

        /// <summary>K with the pad open: shut as in the piano roll, marker mode ending with it.</summary>
        public void CloseKeypad() => RollKeypad?.CloseKeypad();

        /// <inheritdoc/>
        public bool TryExecuteKeypadKey(KeypadKey key)
        {
            var roll = RollKeypad;
            if (roll == null) return false;
            if (key == KeypadKey.Enter && !roll.IsKeypadOpen) return false;
            return roll.TryExecuteKeypadKey(key);
        }

        /// <summary>J or L: with the pad shut it is opened near the triangle first, then the
        /// menu once the pad has been drawn, as the piano roll does.</summary>
        public bool TryOpenKeypadMenu(Key key)
        {
            var roll = RollKeypad;
            if (roll == null || key is not (Key.J or Key.L)) return false;
            if (roll.IsKeypadOpen) return roll.TryOpenKeypadMenu(key);
            OpenKeypad();
            if (!roll.IsKeypadOpen) return false;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { roll.TryOpenKeypadMenu(key); } catch { }
            }), DispatcherPriority.Background);
            return true;
        }

        /// <summary>Never called: the Notation is not registered with the coordinator, and the
        /// piano roll sets its own keypad aside.</summary>
        public void SetKeypadAsideForHandoff() { }

        /// <summary>Where the keypad opens from the Notation, in screen pixels: the triangle's
        /// point when it stands in the visible score, else the pointer when it is over the
        /// score, else the score's top-left corner. Null while the view is not on screen.</summary>
        private Point? KeypadPlaceOnScreen()
        {
            if (PresentationSource.FromVisual(NotationScroll) == null) return null;
            var shown = new Rect(NotationScroll.PointToScreen(new Point(0, 0)),
                                 NotationScroll.PointToScreen(new Point(NotationScroll.ViewportWidth, NotationScroll.ViewportHeight)));
            if (CursorGrab.IsVisible)
            {
                var point = CursorGrab.PointToScreen(new Point(CursorGrabWidth / 2.0, CursorGrabHeight));
                if (shown.Contains(point)) return point;
            }
            if (NearInvocationPlacement.TryGetCursorPos(out var pointer))
            {
                var at = new Point(pointer.X, pointer.Y);
                if (shown.Contains(at)) return at;
            }
            return shown.TopLeft;
        }
    }
}
