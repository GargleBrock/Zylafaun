using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The house notification (ruling D22, 2026-07-25) — distinct from the bordered
/// message box (<see cref="MessageBoxLite"/>). A small borderless window holding
/// only the message text and a "Don't show this message again" checkbox: no title
/// bar, no buttons. It closes when the user clicks anywhere on the screen — a
/// click inside it (except on the checkbox) closes it directly, and a click
/// anywhere else deactivates the window, which also closes it. No keystroke
/// dismisses it (ruling D4: a bare Enter must never act as a submit).
///
/// Left alone, it dismisses itself: 3 seconds after it shows it begins fading,
/// reaches total transparency 1 second later, and closes. It sits horizontally
/// centered on its owner window, its vertical center two-thirds of the way up
/// that window (the screen work area stands in when there is no owner).
///
/// Checking the box records the notification's key via
/// <see cref="InfoDialogSuppression"/> — the same store the message-box checkbox
/// writes — so Settings ▸ "Restore suppressed notices" restores notifications too.
/// </summary>
public partial class NotificationWindow : Window
{
    /// <summary>
    /// How long the card stands at full opacity before its fade begins, when the
    /// caller names no other time. The fade itself takes a third of the hold.
    /// </summary>
    public static readonly TimeSpan DefaultHold = TimeSpan.FromSeconds(3);

    private readonly string? _suppressionKey;
    private readonly string _suppressionTitle;
    private readonly TimeSpan _hold;
    private bool _closing;

    private NotificationWindow(string message, string? suppressionKey, string suppressionTitle, TimeSpan hold)
    {
        InitializeComponent();
        _suppressionKey = suppressionKey;
        _suppressionTitle = suppressionTitle;
        _hold = hold;
        MessageText.Text = message;
        if (string.IsNullOrEmpty(suppressionKey))
            DontShowAgainCheckBox.Visibility = Visibility.Collapsed;

        Deactivated += (_, _) => CloseOnce();
        PreviewMouseLeftButtonDown += OnAnyMouseDown;
        PreviewMouseRightButtonDown += OnAnyMouseDown;
        Loaded += (_, _) =>
        {
            PositionTwoThirdsUpOwner();
            BeginAutoFade();
        };
    }

    /// <summary>
    /// Places the card horizontally centered on the owner window, with the
    /// card's vertical center two-thirds of the way up that window (one third
    /// of the owner's height down from its top). With no owner, the screen
    /// work area stands in. Runs on Loaded, after SizeToContent has settled
    /// this window's own size.
    /// </summary>
    private void PositionTwoThirdsUpOwner()
    {
        double hostLeft, hostTop, hostWidth, hostHeight;
        if (Owner is { } owner && PresentationSource.FromVisual(owner) is { } source)
        {
            // Owner.Left/Top report the restore bounds while the owner is
            // maximized — read the true on-screen origin instead, converted
            // from device pixels back to device-independent units.
            Point origin = source.CompositionTarget.TransformFromDevice.Transform(
                owner.PointToScreen(new Point(0, 0)));
            hostLeft = origin.X;
            hostTop = origin.Y;
            hostWidth = owner.ActualWidth;
            hostHeight = owner.ActualHeight;
        }
        else
        {
            Rect area = SystemParameters.WorkArea;
            hostLeft = area.Left;
            hostTop = area.Top;
            hostWidth = area.Width;
            hostHeight = area.Height;
        }
        Left = hostLeft + (hostWidth - ActualWidth) / 2;
        Top = hostTop + hostHeight / 3 - ActualHeight / 2;
    }

    private void BeginAutoFade()
    {
        var fade = new DoubleAnimation
        {
            From = 1.0,
            To = 0.0,
            BeginTime = _hold,
            Duration = TimeSpan.FromTicks(_hold.Ticks / 3),
            FillBehavior = FillBehavior.HoldEnd,
        };
        fade.Completed += (_, _) => CloseOnce();
        BeginAnimation(OpacityProperty, fade);
    }

    private void OnAnyMouseDown(object sender, MouseButtonEventArgs e)
    {
        // A click on the checkbox (or its label text) toggles it and must not
        // dismiss the notification; every other click inside the card closes it.
        for (DependencyObject? cur = e.OriginalSource as DependencyObject; cur != null;
             cur = cur is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(cur)
                 : LogicalTreeHelper.GetParent(cur))
        {
            if (cur == DontShowAgainCheckBox) return;
        }
        CloseOnce();
    }

    private void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (!string.IsNullOrEmpty(_suppressionKey) && DontShowAgainCheckBox.IsChecked == true)
            InfoDialogSuppression.Suppress(_suppressionKey!, _suppressionTitle);
        base.OnClosed(e);
    }

    /// <summary>
    /// Shows the notification, modeless, horizontally centered on
    /// <paramref name="owner"/> with its vertical center two-thirds of the way
    /// up that window (or the screen work area when owner is null). When the
    /// user previously suppressed <paramref name="suppressionKey"/>, nothing is
    /// shown. Passing a null key hides the checkbox and the notification
    /// always shows.
    /// </summary>
    /// <param name="suppressionTitle">
    /// Readable name recorded beside the key in the suppression list, for the
    /// Settings restore screen.
    /// </param>
    /// <param name="visibleFor">
    /// How long the card stands before it starts to fade; <see cref="DefaultHold"/>
    /// when null. The fade takes a third of it, so the card is gone at four thirds.
    /// </param>
    public static void Show(string message, string? suppressionKey = null,
        string suppressionTitle = "", Window? owner = null, TimeSpan? visibleFor = null)
    {
        if (!string.IsNullOrEmpty(suppressionKey) && InfoDialogSuppression.IsSuppressed(suppressionKey!))
            return;

        var notification = new NotificationWindow(message, suppressionKey, suppressionTitle, visibleFor ?? DefaultHold);
        notification.WindowStartupLocation = WindowStartupLocation.Manual;
        if (owner != null)
            notification.Owner = owner;
        notification.Show();
    }
}
