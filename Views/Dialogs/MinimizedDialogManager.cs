using System;
using System.Collections.Generic;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Tracks DialogLiteWindow instances that have been minimized via the corner minus button.
/// The MinimizedDialogsLane subscribes to these events to display rotated, clickable
/// labels that allow the user to restore the dialog.
/// </summary>
public static class MinimizedDialogManager
{
    private static readonly HashSet<DialogLiteWindow> _minimized = new();

    public static event EventHandler<MinimizedDialogEventArgs>? DialogMinimized;
    public static event EventHandler<MinimizedDialogEventArgs>? DialogRestored;

    public static IReadOnlyCollection<DialogLiteWindow> MinimizedDialogs => _minimized;

    public static bool IsMinimized(DialogLiteWindow dialog)
    {
        return dialog != null && _minimized.Contains(dialog);
    }

    public static void Minimize(DialogLiteWindow dialog, string title)
    {
        if (dialog == null) return;
        if (_minimized.Add(dialog))
        {
            try { dialog.Hide(); } catch { }
            DialogMinimized?.Invoke(null, new MinimizedDialogEventArgs(dialog, title));
        }
    }

    public static void Restore(DialogLiteWindow dialog)
    {
        if (dialog == null) return;
        if (_minimized.Remove(dialog))
        {
            try
            {
                dialog.Show();
                dialog.Activate();
            }
            catch { }
            DialogRestored?.Invoke(null, new MinimizedDialogEventArgs(dialog, dialog.DialogTitle ?? string.Empty));
        }
    }

    public static bool TryRestore(DialogLiteWindow dialog)
    {
        if (!IsMinimized(dialog))
            return false;

        Restore(dialog);
        return true;
    }

    public static void Forget(DialogLiteWindow dialog)
    {
        if (dialog == null) return;
        if (_minimized.Remove(dialog))
        {
            DialogRestored?.Invoke(null, new MinimizedDialogEventArgs(dialog, dialog.DialogTitle ?? string.Empty));
        }
    }
}

public sealed class MinimizedDialogEventArgs : EventArgs
{
    public DialogLiteWindow Dialog { get; }
    public string Title { get; }

    public MinimizedDialogEventArgs(DialogLiteWindow dialog, string title)
    {
        Dialog = dialog;
        Title = title;
    }
}
