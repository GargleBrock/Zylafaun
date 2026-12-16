using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zylafaun.Diagnostics
{
    /// <summary>
    /// TEMPORARY (2026-10-30): a running record of what he does with the docking windows and
    /// the Notation window, one line per action in startup-log.txt (written at once, so it
    /// survives a crash), kept until the crash he met "while moving the window" is found — a
    /// NullReferenceException inside the docking library's drag code that a test copy could not
    /// reproduce. Each line starts "[TRACE]". Remove this class and its calls once found.
    /// </summary>
    internal static class DockingActionTrace
    {
        public static void Log(string message) => StartupLogger.Log("[TRACE] " + message);

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, object> _watched = new();

        public static string CtrlState
            => (Keyboard.Modifiers & ModifierKeys.Control) != 0 ? "Ctrl HELD" : "no Ctrl";

        /// <summary>Registers the program-wide mouse-press record; call once.</summary>
        public static void Start()
        {
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseLeftButtonDownEvent,
                new MouseButtonEventHandler((sender, e) =>
                {
                    if (sender is Window w)
                        Log($"press in {WindowName(w)} on {Describe(e.OriginalSource as DependencyObject)}, {CtrlState}");
                }), handledEventsToo: true);
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseLeftButtonUpEvent,
                new MouseButtonEventHandler((sender, e) =>
                {
                    if (sender is Window w)
                        Log($"release in {WindowName(w)}, {CtrlState}");
                }), handledEventsToo: true);
            Log("started");
        }

        /// <summary>Records the window-message side of a window: a press on its frame or title
        /// bar (drawn by the system, outside WPF's mouse events), and each move or resize.</summary>
        public static void Watch(Window window)
        {
            if (_watched.TryGetValue(window, out _)) return;
            _watched.Add(window, new object());
            void Add()
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
                if (source == null) return;
                source.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    const int WM_NCLBUTTONDOWN = 0x00A1, WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
                    switch (msg)
                    {
                        case WM_NCLBUTTONDOWN:
                            Log($"frame press in {WindowName(window)}: {HitName(wParam.ToInt64())}, {CtrlState}");
                            break;
                        case WM_ENTERSIZEMOVE:
                            Log($"move or resize BEGINS: {WindowName(window)}, {CtrlState}");
                            break;
                        case WM_EXITSIZEMOVE:
                            Log($"move or resize ENDS: {WindowName(window)}, {CtrlState}");
                            break;
                    }
                    return IntPtr.Zero;
                });
            }
            if (new WindowInteropHelper(window).Handle != IntPtr.Zero) Add();
            else window.SourceInitialized += (_, _) => Add();
        }

        private static string HitName(long hit) => hit switch
        {
            2 => "title bar",
            8 => "minimize button",
            9 => "maximize button",
            20 => "close button",
            >= 10 and <= 17 => "border",
            _ => "frame part " + hit
        };

        public static string WindowName(Window w)
        {
            if (w is AvalonDock.Controls.LayoutFloatingWindowControl fw)
            {
                var titles = fw.Model is AvalonDock.Layout.ILayoutContainer held
                    ? AvalonDock.Layout.Extensions.Descendents(held).OfType<AvalonDock.Layout.LayoutContent>().Select(c => c.Title)
                    : Enumerable.Empty<string>();
                return $"docking window [{string.Join(",", titles)}]" + (fw.Model?.Root == null ? " (ITS LAYOUT RECORD IS DETACHED)" : "");
            }
            if (w.GetType().Name == "OverlayWindow") return "the docking drop-target overlay";
            return string.IsNullOrEmpty(w.Title) ? w.GetType().Name : $"'{w.Title}' ({w.GetType().Name})";
        }

        /// <summary>The part of a window under a press, named by the nearest recognizable
        /// element above it.</summary>
        public static string Describe(DependencyObject? start)
        {
            for (var cur = start; cur != null;
                 cur = cur is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(cur) : LogicalTreeHelper.GetParent(cur))
            {
                switch (cur)
                {
                    case System.Windows.Controls.Button b when !string.IsNullOrEmpty(b.Name):
                        return "button " + b.Name;
                    case System.Windows.Controls.Primitives.ButtonBase b:
                        return "a button" + (b.ToolTip is string t ? $" ('{t}')" : "") + KindOf(b);
                    case AvalonDock.Controls.LayoutAnchorableTabItem tab:
                        return $"tab '{(tab.Model as AvalonDock.Layout.LayoutContent)?.Title}'";
                    case AvalonDock.Controls.LayoutDocumentTabItem tab:
                        return $"document tab '{(tab.Model as AvalonDock.Layout.LayoutContent)?.Title}'";
                    case AvalonDock.Controls.AnchorablePaneTitle title:
                        return $"pane title bar '{(title.Model as AvalonDock.Layout.LayoutContent)?.Title}'";
                    case AvalonDock.Controls.LayoutAnchorableControl a:
                        return $"inside docking content '{(a.Model as AvalonDock.Layout.LayoutContent)?.Title}'";
                    case AvalonDock.Controls.LayoutDocumentControl d:
                        return $"inside document '{(d.Model as AvalonDock.Layout.LayoutContent)?.Title}'";
                    case Window w:
                        return "the window itself";
                }
            }
            return start?.GetType().Name ?? "nothing";
        }

        /// <summary>
        /// What a button with no name of its own is (2026-12-07): its kind and the control it
        /// is a part of, as " [RepeatButton of ZySlider GraySlider]", " [ToggleButton of
        /// DropList AdvanceList]", " [RepeatButton of ScrollBar of ScrollViewer NotationScroll]"
        /// or " [the window's X]". "a button" alone could not be told apart afterwards.
        /// </summary>
        private static string KindOf(System.Windows.Controls.Primitives.ButtonBase b)
        {
            if (ReferenceEquals(b.Command, Views.Dialogs.DialogLiteWindow.CancelCommand))
                return " [the window's X]";
            string kind = b.GetType().Name + (string.IsNullOrEmpty(b.Name) ? "" : " " + b.Name);
            var owner = b.TemplatedParent as FrameworkElement;
            for (int level = 0; owner != null && owner is not Window && level < 2; level++)
            {
                kind += " of " + owner.GetType().Name + (string.IsNullOrEmpty(owner.Name) ? "" : " " + owner.Name);
                owner = owner.TemplatedParent as FrameworkElement;
            }
            return $" [{kind}]";
        }
    }
}
