using System.ComponentModel;
using System.Reflection;
using System.Windows;
using Zylafaun.Diagnostics;

namespace Zylafaun.Views
{
    /// <summary>
    /// Ruling D490 (his order 2026-11-11): every menu that drops from a window's menu bar
    /// stands with its left side on its heading's left side, and every submenu opens on
    /// the RIGHT of its parent menu.
    /// <para>The cause, measured 2026-11-01 (D422 third amendment) and again 2026-11-11:
    /// Windows' "right-handed" menu setting is on on his machine
    /// (<see cref="SystemParameters.MenuDropAlignment"/> true). WPF reads that setting
    /// every time it places a popup and, while it is on, mirrors the placement — a drop
    /// under a heading lines up its RIGHT side with the heading's, so a wide menu hangs off
    /// to the left, and a submenu set to open on the right opens on the left. Measured in a
    /// scratch program at his 2.25 scale: the drop's first entry stood 521 device pixels
    /// left of its heading and the submenu 904 left of its parent; with the setting off for
    /// the program, 7 and 3 to the right (each entry's own inset).</para>
    /// <para>WPF offers no switch for this, so the setting is turned off for THIS PROGRAM
    /// ONLY, by the private field the property reads from once its cache is filled; Windows
    /// and every other program keep it. It covers every popup that leans on the setting:
    /// the menu bars' drops and submenus, context menus (which now open to the right of the
    /// pointer, the submenus of a context menu to the right of it), and the stock drop
    /// lists. When Windows announces a settings change WPF refills the cache from Windows
    /// and raises <see cref="SystemParameters.StaticPropertyChanged"/>; the setting is
    /// turned off again there (measured: both the one-setting and the every-setting
    /// refills raise it).</para>
    /// <para>If a later .NET renames the field, nothing breaks: the startup log says so and
    /// the menus fall back to Windows' setting.</para>
    /// </summary>
    public static class MenusOpenRightward
    {
        private static FieldInfo? _field;

        /// <summary>Turns the mirroring off for the program and keeps it off. Called once,
        /// first thing in <see cref="App"/>'s startup.</summary>
        public static void Install()
        {
            if (_field != null) { Apply(); return; }

            _field = typeof(SystemParameters).GetField("_menuDropAlignment", BindingFlags.NonPublic | BindingFlags.Static);
            if (_field == null || _field.FieldType != typeof(bool))
            {
                _field = null;
                StartupLogger.Log("D490: SystemParameters._menuDropAlignment not found; menus follow Windows' right-handed setting");
                return;
            }

            bool windows = SystemParameters.MenuDropAlignment;
            Apply();
            SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
            StartupLogger.Log($"D490: menus drop from their heading's left side and submenus open on the right (Windows' right-handed menu setting is {(windows ? "on" : "off")})");
        }

        /// <summary>Whether the program's menus now drop to the right (false = WPF reads
        /// <see cref="SystemParameters.MenuDropAlignment"/> as off).</summary>
        public static bool IsInForce => _field != null && !SystemParameters.MenuDropAlignment;

        private static void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.MenuDropAlignment)) Apply();
        }

        private static void Apply()
        {
            // Reading the property first fills its cache from Windows, so the value set
            // below is the one the cache holds until the next settings change.
            if (_field != null && SystemParameters.MenuDropAlignment)
                _field.SetValue(null, false);
        }
    }
}
