using System.Reflection;
using System.Windows;
using Zylafaun.Diagnostics;

namespace Zylafaun.Views
{
    /// <summary>
    /// Closes the tooltip WPF's tooltip service has open (or about to open), through the service
    /// itself, so that it also forgets the "safe area" it keeps for a tooltip the mouse opened.
    ///
    /// Why (D482 first amendment, 2026-11-10, a crash met in a test copy): when the mouse opens a
    /// tooltip, the service records the window the tooltip's control stands in, and on every
    /// mouse move afterwards asks that window where the pointer is, for as long as the control is
    /// shown in ANY window. A view moved from one window into another with a tooltip of its open
    /// — the Blackboard or the Notation handed to the docking system or back — leaves the service
    /// asking the window that was closed: "Invalid window handle" at the next mouse move, and the
    /// program ends. Closing the tooltip directly (IsOpen = false) does not help: the service
    /// keeps the record until it dismisses the tooltip itself. So before a view is moved between
    /// windows this asks the service to dismiss it.
    ///
    /// The service offers no public way to do so; its own private dismissal is called by
    /// reflection. Should a later .NET rename it, this does nothing (logged once) and the test
    /// <c>ToolTipDismissal_FindsTheTooltipServicesDismissal</c> fails.
    /// </summary>
    internal static class ToolTipDismissal
    {
        private static readonly PropertyInfo? CurrentService;
        private static readonly MethodInfo? DismissToolTips;
        private static bool _missingLogged;

        static ToolTipDismissal()
        {
            try
            {
                var service = typeof(FrameworkElement).Assembly.GetType("System.Windows.Controls.PopupControlService");
                CurrentService = service?.GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                DismissToolTips = service?.GetMethod("DismissToolTips", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null, types: System.Type.EmptyTypes, modifiers: null);
            }
            catch
            {
                CurrentService = null;
                DismissToolTips = null;
            }
        }

        /// <summary>True when the tooltip service's own dismissal was found.</summary>
        internal static bool IsAvailable => CurrentService != null && DismissToolTips != null;

        /// <summary>
        /// True for the fault itself: "Invalid window handle" (Windows error 1400) thrown from the
        /// tooltip service's safe-area test. The program's last-chance handler recognises it,
        /// dismisses the tooltip (which drops the stale record, so it is not met again at the
        /// next mouse move) and carries on, instead of ending the program: the dismissal before
        /// a view moves covers the case understood, this covers any other way of meeting it.
        /// </summary>
        internal static bool IsStaleSafeAreaFault(System.Exception? ex)
            => ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1400 } w
               && (w.StackTrace?.Contains("PopupControlService.ConvexHull.ContainsMousePoint", System.StringComparison.Ordinal) ?? false);

        /// <summary>Dismisses the open and the pending tooltip, wherever they are. Call on the
        /// UI thread, before a view is moved from one window to another.</summary>
        internal static void DismissAll()
        {
            if (!IsAvailable)
            {
                if (!_missingLogged)
                    StartupLogger.Log("ToolTipDismissal: the tooltip service's dismissal was not found; tooltips are not closed before a view moves between windows");
                _missingLogged = true;
                return;
            }
            try
            {
                if (CurrentService!.GetValue(null) is { } service)
                    DismissToolTips!.Invoke(service, null);
            }
            catch (System.Exception ex)
            {
                StartupLogger.Log("ToolTipDismissal failed: " + ex.Message);
            }
        }
    }
}
