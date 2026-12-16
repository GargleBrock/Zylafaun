using System;
using System.Linq;
using System.Windows;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// D427 second amendment (his order 2026-11-19: "convert all the Windows message boxes to
/// ours"): the house message box (<see cref="MessageBoxLite"/>) behind the argument lists of
/// the Windows message box, so every place that showed a Windows box shows ours with the same
/// text, title, buttons and answer. The house box is topmost, a quarter of its screen wide
/// (D427), and appears by the pointer.
///
/// The buttons: OK alone; OK / Cancel; Yes / No; Yes / No / Cancel. Closing the box by its
/// corner X, Escape or Space answers as the safe button does: Cancel where there is one, No
/// for Yes / No, OK for OK alone.
///
/// The Windows icon becomes the color of the inner border: Information and no icon blue,
/// Question blue, Warning and Error orange.
/// </summary>
public static class HouseMessageBox
{
    public static MessageBoxResult Show(string messageBoxText)
        => Show(null, messageBoxText, string.Empty, MessageBoxButton.OK, MessageBoxImage.None);

    public static MessageBoxResult Show(string messageBoxText, string caption)
        => Show(null, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.None);

    public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button)
        => Show(null, messageBoxText, caption, button, MessageBoxImage.None);

    public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon)
        => Show(null, messageBoxText, caption, button, icon);

    public static MessageBoxResult Show(Window? owner, string messageBoxText)
        => Show(owner, messageBoxText, string.Empty, MessageBoxButton.OK, MessageBoxImage.None);

    public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption)
        => Show(owner, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.None);

    public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button)
        => Show(owner, messageBoxText, caption, button, MessageBoxImage.None);

    public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption,
        MessageBoxButton button, MessageBoxImage icon)
    {
        var app = Application.Current;
        // No program object (a bare test host): there is no house style to draw the box with.
        if (app == null)
            return MessageBox.Show(messageBoxText, caption, button, icon);
        // A Windows box may be shown from any thread; ours belongs to the program's own.
        if (!app.Dispatcher.CheckAccess())
            return app.Dispatcher.Invoke(() => Show(owner, messageBoxText, caption, button, icon));

        owner ??= app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var mode = ModeFor(icon);
        switch (button)
        {
            case MessageBoxButton.OKCancel:
                return MessageBoxLite.ShowConfirmOverride(messageBoxText, caption, owner, "OK", "Cancel", mode)
                    ? MessageBoxResult.OK : MessageBoxResult.Cancel;
            case MessageBoxButton.YesNo:
                return MessageBoxLite.ShowConfirmOverride(messageBoxText, caption, owner, "Yes", "No", mode)
                    ? MessageBoxResult.Yes : MessageBoxResult.No;
            case MessageBoxButton.YesNoCancel:
                return MessageBoxLite.ShowChoices(messageBoxText, caption, owner, new[] { "Yes", "No" }, "Cancel", mode) switch
                {
                    0 => MessageBoxResult.Yes,
                    1 => MessageBoxResult.No,
                    _ => MessageBoxResult.Cancel,
                };
            default:
                MessageBoxLite.Show(messageBoxText, caption, owner, null, mode);
                return MessageBoxResult.OK;
        }
    }

    /// <summary>The inner border's color for a Windows icon.</summary>
    internal static MessageBoxLiteMode ModeFor(MessageBoxImage icon) => icon switch
    {
        MessageBoxImage.Warning => MessageBoxLiteMode.InvalidOperation,
        MessageBoxImage.Error => MessageBoxLiteMode.InvalidOperation,
        MessageBoxImage.Question => MessageBoxLiteMode.OptionSelection,
        _ => MessageBoxLiteMode.Informational,
    };
}
