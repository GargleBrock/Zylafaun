using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls;

/// <summary>
/// Narrow vertical strip on the right edge of the piano roll. Each minimized
/// DialogLiteWindow is represented by a 90-degree clockwise rotated TextBlock
/// (clickable, no button chrome). Clicking restores the dialog.
/// </summary>
public sealed class MinimizedDialogsLane : Border
{
    private readonly StackPanel _stack;
    private readonly Dictionary<DialogLiteWindow, TextBlock> _entries = new();

    public MinimizedDialogsLane()
    {
        Width = 18;
        Background = new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x26));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        BorderThickness = new Thickness(1, 0, 0, 0);
        Visibility = Visibility.Collapsed;

        _stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top
        };
        Child = _stack;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        MinimizedDialogManager.DialogMinimized += OnDialogMinimized;
        MinimizedDialogManager.DialogRestored += OnDialogRestored;

        // Sync any dialogs that were already minimized before this lane was created.
        foreach (var dlg in MinimizedDialogManager.MinimizedDialogs)
        {
            if (!_entries.ContainsKey(dlg))
                AddEntry(dlg, dlg.DialogTitle ?? string.Empty);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        MinimizedDialogManager.DialogMinimized -= OnDialogMinimized;
        MinimizedDialogManager.DialogRestored -= OnDialogRestored;
    }

    private void OnDialogMinimized(object? sender, MinimizedDialogEventArgs e)
        => AddEntry(e.Dialog, e.Title);

    private void OnDialogRestored(object? sender, MinimizedDialogEventArgs e)
        => RemoveEntry(e.Dialog);

    private void AddEntry(DialogLiteWindow dialog, string title)
    {
        if (_entries.ContainsKey(dialog)) return;

        var label = new TextBlock
        {
            Text = string.IsNullOrEmpty(title) ? "Dialog" : title,
            Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0)),
            FontSize = 11,
            Margin = new Thickness(0, 6, 0, 6),
            Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Center,
            // Rotate 90 degrees clockwise: text reads top-to-bottom.
            LayoutTransform = new RotateTransform(90),
            ToolTip = "Click to restore",
            Background = Brushes.Transparent
        };

        label.MouseEnter += (_, _) => label.Foreground = new SolidColorBrush(Color.FromRgb(0x3C, 0xAB, 0xAD));
        label.MouseLeave += (_, _) => label.Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0));
        label.MouseLeftButtonUp += (_, _) => MinimizedDialogManager.Restore(dialog);

        _entries[dialog] = label;
        _stack.Children.Add(label);
        UpdateVisibility();
    }

    private void RemoveEntry(DialogLiteWindow dialog)
    {
        if (_entries.TryGetValue(dialog, out var label))
        {
            _stack.Children.Remove(label);
            _entries.Remove(dialog);
            UpdateVisibility();
        }
    }

    private void UpdateVisibility()
    {
        Visibility = _entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
