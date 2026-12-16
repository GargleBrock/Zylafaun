using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One keypad at a time, program-wide — his ruling D392 (2026-10-22): "You can only have
    /// one keypad open at a time … that keypad should convert to the one associated with that
    /// window. That should be a general principle."
    ///
    /// <para><b>Every host keeps its own keypad</b> — its own title bar, button lane and key
    /// operations. What this class adds is that only one of them is on screen at once, and
    /// that while one is open it FOLLOWS the user: a click or the keyboard going into another
    /// window that has a keypad sets the open one aside and opens that window's in its place.</para>
    ///
    /// <para><b>Where it stands</b> (D392 second amendment, replacing the first): over the
    /// window most recently worked in, at the place it last had IN THAT WINDOW. Each host's
    /// popup keeps its own placement while it is set aside, so working back and forth
    /// between two windows brings each keypad back to where it was in that window.</para>
    ///
    /// <para><b>The changeover is marked</b> (D392): the grey band round the keys brightens
    /// to the highlight colour and fades back over half a second
    /// (<see cref="KeypadControl.FlashBorder"/>).</para>
    ///
    /// <para><b>Joining the rule.</b> A host calls <see cref="Register"/> once its parts are
    /// built. Which window the user is in is found the way the K key finds it
    /// (<see cref="KeypadShortcut"/>), so a host nested in a window answers for that window.</para>
    /// </summary>
    public static class KeypadCoordinator
    {
        private static readonly List<WeakReference<IKeypadHost>> Hosts = new();
        private static bool _installed;

        /// <summary>Where each keypad stood when it was set aside for another window, so it comes
        /// back there (D392 second amendment). Kept here rather than trusted to the host: the
        /// piano roll's own close handling and its click-to-open paths re-anchor the popup.</summary>
        private static readonly Dictionary<Popup, (PlacementMode Mode, double H, double V)> Parked = new();

        /// <summary>Adds a host to the rule. Call once its keypad popup exists.</summary>
        public static void Register(IKeypadHost host)
        {
            Install();
            if (LiveHosts().Any(h => ReferenceEquals(h, host))) return;
            var popup = host.HostedKeypadPopup;
            if (popup == null) return;
            Hosts.Add(new WeakReference<IKeypadHost>(host));
            popup.Opened += (_, _) => OnKeypadOpened(host);
        }

        private static void Install()
        {
            if (_installed) return;
            _installed = true;
            // Class handlers on Window: the keypads' own popups are not inside any Window,
            // so a press on a keypad key never counts as moving into a window.
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseDownEvent,
                new MouseButtonEventHandler((s, e) => Consider(e.OriginalSource as DependencyObject, s as Window)), true);
            EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewGotKeyboardFocusEvent,
                new KeyboardFocusChangedEventHandler((s, e) => Consider(e.NewFocus as DependencyObject, s as Window)), true);
        }

        private static List<IKeypadHost> LiveHosts()
        {
            Hosts.RemoveAll(w => !w.TryGetTarget(out _));
            var live = new List<IKeypadHost>();
            foreach (var w in Hosts)
                if (w.TryGetTarget(out var h)) live.Add(h);
            return live;
        }

        /// <summary>The user has moved into a window. If a keypad is open elsewhere and this
        /// window has one of its own, it takes over.</summary>
        private static void Consider(DependencyObject? source, Window? window)
        {
            try
            {
                var hosts = LiveHosts();
                var open = hosts.FirstOrDefault(h => h.IsKeypadOpen);
                if (open == null) return;

                var target = KeypadShortcut.FindHost(source, window).Host;
                if (target == null || ReferenceEquals(target, open)) return;
                if (!hosts.Any(h => ReferenceEquals(h, target))) return;

                // A click on the target's own keypad button is left to that button: it opens
                // the pad itself, and OnKeypadOpened does the rest. Opening it here first
                // would have the button's click shut it again.
                if (target.HostedKeypadPopup?.PlacementTarget is DependencyObject button && IsWithin(source, button)) return;

                (window?.Dispatcher ?? Application.Current.Dispatcher).BeginInvoke(new Action(() =>
                {
                    try
                    {
                        if (!open.IsKeypadOpen || target.IsKeypadOpen) return;
                        Unpark(target.HostedKeypadPopup);
                        target.OpenKeypad();
                    }
                    catch { }
                }));
            }
            catch { }
        }

        /// <summary>A keypad has opened — by the changeover above, its own button, or K.
        /// Any other keypad on screen is set aside, and the new one slides into its place
        /// from where the old one stood (D396) and flashes.</summary>
        private static void OnKeypadOpened(IKeypadHost opened)
        {
            try
            {
                var others = LiveHosts().Where(h => !ReferenceEquals(h, opened) && h.IsKeypadOpen).ToList();
                // Opened by its own button, K or a click-to-open path rather than the changeover:
                // still back where it was in its window.
                Unpark(opened.HostedKeypadPopup);
                if (others.Count == 0) return;
                // Where the keypad stood before the changeover, read while the old one is still up.
                var from = ScreenTopLeft(others[0].HostedKeypadPopup);
                foreach (var other in others)
                {
                    if (other.HostedKeypadPopup is { } p)
                    {
                        StopSlide(p);
                        Parked[p] = (p.Placement, p.HorizontalOffset, p.VerticalOffset);
                    }
                    other.SetKeypadAsideForHandoff();
                }
                SlideInto(opened.HostedKeypadPopup, from);
                FindKeypad(opened.HostedKeypadPopup?.Child)?.FlashBorder();
            }
            catch { }
        }

        private static void Unpark(Popup? popup)
        {
            if (popup == null) return;
            StopSlide(popup);
            if (!Parked.Remove(popup, out var at)) return;
            popup.Placement = at.Mode;
            popup.HorizontalOffset = at.H;
            popup.VerticalOffset = at.V;
        }

        /// <summary>D396: the changed-over keypad is not put at its place, it SLIDES there from
        /// where the old one stood, easing to a stop. Half a second, the flash's time, so the
        /// two end together.</summary>
        private static readonly Duration SlideDuration = new(TimeSpan.FromMilliseconds(500));

        /// <summary>Starts the newly opened keypad where the old one stood and slides it to the
        /// place it has just been given. The place itself is untouched: the slide is an
        /// animation over the popup's offsets that lets go when it ends, so a drag, a park or
        /// a close-and-reopen reads the place, never the slide.</summary>
        private static void SlideInto(Popup? popup, Point? from)
        {
            if (popup == null || from == null || popup.Child is not Visual child) return;
            var to = ScreenTopLeft(popup);
            if (to == null) return;
            var dpi = VisualTreeHelper.GetDpi(child);
            var (dx, dy) = SlideDelta(from.Value, to.Value, dpi.DpiScaleX, dpi.DpiScaleY);
            if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5) return;
            var h = popup.HorizontalOffset;
            var v = popup.VerticalOffset;
            popup.BeginAnimation(Popup.HorizontalOffsetProperty, Slide(h + dx, h));
            popup.BeginAnimation(Popup.VerticalOffsetProperty, Slide(v + dy, v));
        }

        private static DoubleAnimation Slide(double from, double to) => new(from, to, SlideDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };

        /// <summary>How far, in layout units, the old keypad's top-left corner lies from the new
        /// one's: the offset the slide starts from, given the two corners in screen pixels.</summary>
        internal static (double X, double Y) SlideDelta(Point from, Point to, double dpiScaleX, double dpiScaleY)
            => ((from.X - to.X) / dpiScaleX, (from.Y - to.Y) / dpiScaleY);

        /// <summary>The keypad's top-left corner in screen pixels, or null while it is not on screen.</summary>
        private static Point? ScreenTopLeft(Popup? popup)
        {
            if (popup?.IsOpen != true || popup.Child is not UIElement child) return null;
            if (PresentationSource.FromVisual(child) == null) return null;
            return child.PointToScreen(new Point(0, 0));
        }

        /// <summary>Ends a slide before its time, the keypad going straight to its place.</summary>
        private static void StopSlide(Popup popup)
        {
            popup.BeginAnimation(Popup.HorizontalOffsetProperty, null);
            popup.BeginAnimation(Popup.VerticalOffsetProperty, null);
        }

        /// <summary>Ends a slide where it has got to, making that the keypad's place, so a drag
        /// begun during the slide starts from what is on screen.</summary>
        public static void SettleSlide(Popup? popup)
        {
            if (popup == null) return;
            try
            {
                var h = popup.HorizontalOffset;
                var v = popup.VerticalOffset;
                StopSlide(popup);
                popup.HorizontalOffset = h;
                popup.VerticalOffset = v;
            }
            catch { }
        }

        private static KeypadControl? FindKeypad(DependencyObject? node)
        {
            if (node == null) return null;
            if (node is KeypadControl pad) return pad;
            if (node is Decorator { Child: { } child }) return FindKeypad(child);
            foreach (var c in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                if (FindKeypad(c) is { } found) return found;
            return null;
        }

        private static bool IsWithin(DependencyObject? node, DependencyObject ancestor)
        {
            for (; node != null; node = node is Visual ? VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
                if (ReferenceEquals(node, ancestor)) return true;
            return false;
        }
    }
}
