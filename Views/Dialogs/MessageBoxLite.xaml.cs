using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Visual mode for <see cref="MessageBoxLite"/>. Drives the color of the INNER
/// accent border only — the border around the text — which states the nature of
/// the message (his order 2026-08-26): blue information, orange moderate warning,
/// magenta loss of data (red until 2026-11-02). The outer DialogLite frame is always the standard highlight
/// color (ZySplitBorderHighlight), set in the XAML, in every mode.
/// </summary>
public enum MessageBoxLiteMode
{
    /// <summary>Warning of moderate severity (invalid operation / state). Orange (the historical default look).</summary>
    InvalidOperation,

    /// <summary>Loss of data if the user proceeds the wrong way. Magenta (red until 2026-11-02, D247 first amendment).</summary>
    DeletionWarning,

    /// <summary>Neutral informational notice. Blue.</summary>
    Informational,

    /// <summary>Option selection. Blue, as an informational-severity message.</summary>
    OptionSelection,
}

public partial class MessageBoxLite : DialogLiteWindow
{
    /// <summary>
    /// The window a message box may take as its owner: <paramref name="owner"/> while it is
    /// on screen, else the main window while that is, else none. A window that has closed
    /// (or was never shown) cannot own another; setting it threw and took the program down
    /// (his crash 2026-11-12, 15:26: Apply to Span's closing message after the Studio had
    /// closed during amanuensis over a span).
    /// </summary>
    private static Window? LiveOwner(Window? owner)
    {
        static bool Live(Window? w)
            => w is not null && new System.Windows.Interop.WindowInteropHelper(w).Handle != IntPtr.Zero;
        if (Live(owner)) return owner;
        var main = Application.Current?.MainWindow;
        return Live(main) ? main : null;
    }

    /// <summary>
    /// A message box does NOT fade in — it appears at once (his ruling
    /// 2026-08-29, amending D52). Every other DialogLite keeps D52's
    /// 0.5-second fade.
    /// </summary>
    protected override bool FadesInOnShow => false;

    /// <summary>
    /// A message box DOES fade out as it closes (his clarification the same day:
    /// "They can have fade-out" was meant as they SHOULD have one). It is the
    /// only DialogLite that does; the rest still vanish at once.
    /// </summary>
    protected override bool FadesOutOnClose => true;

    // Inner-border color per mode. The outer frame does NOT take these — it stays
    // the standard highlight color. The informational blue is a true blue, not the
    // house teal, so it reads as a different color against the teal outer frame.
    private static readonly Brush InvalidOperationBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x8C, 0x00)); // orange
    private static readonly Brush DeletionWarningBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x40, 0xFF)); // magenta, a little brighter than the house #FF00FF (D247 first amendment: the red did not read)
    private static readonly Brush InformationalBrush = new SolidColorBrush(Color.FromRgb(0x40, 0x90, 0xFF)); // blue
    private static readonly Brush OptionSelectionBrush = new SolidColorBrush(Color.FromRgb(0x40, 0x90, 0xFF)); // blue

    private MessageBoxLiteMode _mode = MessageBoxLiteMode.InvalidOperation;

    /// <summary>
    /// Visual mode (color of the inner accent border around the text). Defaults to
    /// <see cref="MessageBoxLiteMode.InvalidOperation"/> (orange), the historical look.
    /// </summary>
    public MessageBoxLiteMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            ApplyMode();
        }
    }

    private static Brush BrushForMode(MessageBoxLiteMode mode) => mode switch
    {
        MessageBoxLiteMode.DeletionWarning => DeletionWarningBrush,
        MessageBoxLiteMode.Informational => InformationalBrush,
        MessageBoxLiteMode.OptionSelection => OptionSelectionBrush,
        _ => InvalidOperationBrush,
    };

    /// <summary>Applies the current <see cref="Mode"/> to the inner accent border.</summary>
    private void ApplyMode()
    {
        if (InnerAccentBorder != null)
        {
            InnerAccentBorder.BorderBrush = BrushForMode(_mode);
        }
    }

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(
            nameof(Message),
            typeof(string),
            typeof(MessageBoxLite),
            new FrameworkPropertyMetadata(string.Empty));

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public static readonly DependencyProperty CaptionProperty =
        DependencyProperty.Register(
            nameof(Caption),
            typeof(string),
            typeof(MessageBoxLite),
            new FrameworkPropertyMetadata(string.Empty, OnCaptionChanged));

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    private static void OnCaptionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MessageBoxLite box)
            box.DialogTitle = (string)e.NewValue;
    }

    public static readonly DependencyProperty OkButtonTextProperty =
        DependencyProperty.Register(
            nameof(OkButtonText),
            typeof(string),
            typeof(MessageBoxLite),
            new FrameworkPropertyMetadata("OK"));

    public string OkButtonText
    {
        get => (string)GetValue(OkButtonTextProperty);
        set => SetValue(OkButtonTextProperty, value);
    }

    public static readonly DependencyProperty OverrideButtonTextProperty =
        DependencyProperty.Register(
            nameof(OverrideButtonText),
            typeof(string),
            typeof(MessageBoxLite),
            new FrameworkPropertyMetadata(string.Empty));

    /// <summary>
    /// Text of the optional affirmative/confirm button (e.g. "Override Locks &amp;
    /// Regenerate"). Only relevant when the dialog is shown via
    /// <see cref="ShowConfirmOverride"/>.
    /// </summary>
    public string OverrideButtonText
    {
        get => (string)GetValue(OverrideButtonTextProperty);
        set => SetValue(OverrideButtonTextProperty, value);
    }

    /// <summary>
    /// Set only by clicking the explicit override button. Every other close path
    /// (Cancel button, corner X, Esc, Space) leaves it false, so a confirm dialog
    /// fails safe — the destructive action proceeds only on a deliberate click.
    /// </summary>
    private bool _overrideChosen;

    /// <summary>
    /// Zero-based index of the choice button the user clicked, for a dialog shown
    /// via <see cref="ShowChoices"/>. Stays -1 on every other close path (Cancel
    /// button, corner X, Esc, Space), so the caller acts only on a deliberate
    /// click of one of the choices.
    /// </summary>
    private int _choiceIndex = -1;

    /// <summary>
    /// When non-null, the dialog shows a "Don't show this message again" checkbox;
    /// checking it and closing records the key (with <see cref="Caption"/>) so this
    /// notice is suppressed on future runs. See <see cref="InfoDialogSuppression"/>.
    /// </summary>
    public string? SuppressionKey { get; set; }

    public MessageBoxLite()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        ApplyMode();
    }

    /// <summary>A quarter of the screen wide, as tall as the text (D427).</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        MessageBoxWidth.Apply(this);
        base.OnSourceInitialized(e);
        // Every box that reaches the screen is written to startup-log.txt with its title
        // and text (2026-12-07): two boxes he met on 2026-12-05 could not be named
        // afterwards, by him or from the log, which held only the press on their OK.
        Diagnostics.StartupLogger.Log($"Message box shown: '{Caption}': {OneLine(Message)}");
    }

    protected override void OnClosed(EventArgs e)
    {
        // Persist suppression on any close path (OK button, corner X, Space) when
        // the user ticked the box and this notice was opened with a key.
        if (!string.IsNullOrEmpty(SuppressionKey) && DontShowAgainCheckBox.IsChecked == true)
            InfoDialogSuppression.Suppress(SuppressionKey!, Caption);
        Diagnostics.StartupLogger.Log($"Message box closed: '{Caption}': "
            + (_overrideChosen ? $"the '{OverrideButtonText}' button"
               : _choiceIndex >= 0 ? $"choice {_choiceIndex + 1}"
               : $"the '{OkButtonText}' button, the X or a key"));
        base.OnClosed(e);
    }

    /// <summary>A message on one line of the log: its line breaks as " / ", and no more
    /// than its first thousand characters.</summary>
    internal static string OneLine(string? message)
    {
        string text = (message ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", " / ");
        return text.Length <= 1000 ? text : text.Substring(0, 1000) + " ...";
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Space bar closes the dialog as if OK were pressed.  Enter is already
        // wired through the OK button's IsDefault binding; Escape is handled
        // by DialogLiteWindow's standard close chrome.
        //
        // Don't hijack Space while the read-only message TextBox has focus — the
        // user may be selecting text to copy, and an accidental Space shouldn't
        // dismiss the dialog out from under them.
        if (e.Key == Key.Space && !MessageTextBox.IsKeyboardFocusWithin)
        {
            DialogResult = true;
            Close();
            e.Handled = true;
        }
    }

    private void OverrideButton_Click(object sender, RoutedEventArgs e)
    {
        _overrideChosen = true;
        TrySetDialogResult(true);
        Close();
    }

    /// <summary>
    /// Displays a modal OK-only message box using the DialogLite chrome.
    /// </summary>
    /// <param name="suppressionKey">
    /// When non-null, a "Don't show this message again" checkbox is shown. If the
    /// user has previously suppressed this key, the dialog is skipped entirely and
    /// <c>true</c> is returned without displaying anything.
    /// </param>
    public static bool? Show(string message, string caption = "", Window? owner = null,
        string? suppressionKey = null, MessageBoxLiteMode mode = MessageBoxLiteMode.InvalidOperation)
    {
        // Honor a prior "don't show again" — behave as if the user accepted it.
        if (!string.IsNullOrEmpty(suppressionKey) && InfoDialogSuppression.IsSuppressed(suppressionKey!))
            return true;

        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = caption ?? string.Empty,
            SuppressionKey = suppressionKey,
            Mode = mode,
        };

        if (!string.IsNullOrEmpty(suppressionKey))
            box.DontShowAgainCheckBox.Visibility = Visibility.Visible;

        owner = LiveOwner(owner);
        if (owner != null)
        {
            box.Owner = owner;
        }
        else
        {
            box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        // Near-invocation placement (his order 2026-08-24): the box appears by the
        // cursor, not centered on the owner or the screen. The owner set above still
        // governs modality and z-order; only the position moves. When the cursor
        // cannot be read, the centered placement above stands as the fallback.
        Views.NearInvocationPlacement.Apply(box);

        return box.ShowDialog();
    }

    /// <summary>
    /// Displays a modal confirm using the DialogLite chrome with two buttons: an
    /// explicit affirmative (<paramref name="overrideButtonText"/>) and a safe
    /// dismiss (<paramref name="cancelButtonText"/>, the default button). Returns
    /// <c>true</c> only when the user deliberately clicks the affirmative button;
    /// every other path (Cancel, Esc, Space, corner X) returns <c>false</c>. Use
    /// for destructive confirmations such as overriding locked nodes.
    /// </summary>
    /// <param name="clearOfTaskbar">True for a box that can be asked for from the taskbar: it
    /// then stands clear of the taskbar's own lists and previews, which Windows draws above
    /// every program's windows (D606).</param>
    public static bool ShowConfirmOverride(string message, string caption, Window? owner,
        string overrideButtonText, string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.InvalidOperation,
        bool clearOfTaskbar = false)
    {
        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = caption ?? string.Empty,
            OkButtonText = cancelButtonText,
            OverrideButtonText = overrideButtonText,
            Mode = mode,
        };
        box.OverrideButton.Visibility = Visibility.Visible;

        owner = LiveOwner(owner);
        if (owner != null)
        {
            box.Owner = owner;
        }
        else
        {
            box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        // Near-invocation placement (his order 2026-08-24): the box appears by the
        // cursor, not centered on the owner or the screen. The owner set above still
        // governs modality and z-order; only the position moves. When the cursor
        // cannot be read, the centered placement above stands as the fallback.
        Views.NearInvocationPlacement.Apply(box, clearOfTaskbar);
        if (clearOfTaskbar) box.ContentRendered += (_, _) => LogWhatCovers(box);

        box.ShowDialog();
        return box._overrideChosen;
    }

    /// <summary>Writes to startup-log.txt where the box stands and which window, if any, is in
    /// front of it at its middle and its corners (D606): a box behind one of the taskbar's
    /// previews cannot be told from a box in front by any other record.</summary>
    private static void LogWhatCovers(MessageBoxLite box)
    {
        try
        {
            IntPtr own = new System.Windows.Interop.WindowInteropHelper(box).Handle;
            if (own == IntPtr.Zero || !GetWindowRect(own, out var r)) return;
            int inX = (r.right - r.left) / 8, inY = (r.bottom - r.top) / 8;
            var covering = new System.Collections.Generic.SortedSet<string>();
            foreach (var (x, y) in new[]
                     {
                         ((r.left + r.right) / 2, (r.top + r.bottom) / 2),
                         (r.left + inX, r.top + inY), (r.right - inX, r.top + inY),
                         (r.left + inX, r.bottom - inY), (r.right - inX, r.bottom - inY),
                     })
            {
                IntPtr at = GetAncestor(WindowFromPoint(new Views.NearInvocationPlacement.POINT { X = x, Y = y }), 2 /* GA_ROOT */);
                if (at == own || at == IntPtr.Zero) continue;
                var name = new System.Text.StringBuilder(128);
                GetClassName(at, name, name.Capacity);
                covering.Add(name.ToString());
            }
            Diagnostics.StartupLogger.Log($"Message box '{box.Caption}' stands at {r.left},{r.top} to {r.right},{r.bottom}; in front of it: "
                + (covering.Count == 0 ? "nothing" : string.Join(", ", covering)));
        }
        catch { /* a record only; never let it break the box */ }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ScreenRect { public int left, top, right, bottom; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out ScreenRect rect);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Views.NearInvocationPlacement.POINT point);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int size);

    /// <summary>
    /// Displays a modal choice box using the DialogLite chrome: the message, a
    /// vertical column of choice buttons (one per entry of
    /// <paramref name="choiceTexts"/>, each its own full-width target), and a
    /// safe dismiss button underneath. Returns the zero-based index of the
    /// choice the user clicked, or -1 when the box was dismissed any other way
    /// (the dismiss button, Esc, Space, corner X) — so the caller acts only on
    /// a deliberate click of a choice.
    /// </summary>
    public static int ShowChoices(string message, string caption, Window? owner,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.OptionSelection)
    {
        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = caption ?? string.Empty,
            OkButtonText = cancelButtonText,
            Mode = mode,
        };

        box.ChoiceButtonsPanel.Visibility = Visibility.Visible;
        for (int i = 0; i < choiceTexts.Count; i++)
        {
            int index = i;
            var choiceButton = new System.Windows.Controls.Button
            {
                Content = choiceTexts[i],
                MinWidth = 220,
                Height = 26,
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 0, 12, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            choiceButton.Click += (_, __) =>
            {
                box._choiceIndex = index;
                box.TrySetDialogResult(true);
                box.Close();
            };
            box.ChoiceButtonsPanel.Children.Add(choiceButton);
        }

        owner = LiveOwner(owner);
        if (owner != null)
        {
            box.Owner = owner;
        }
        else
        {
            box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        // Near-invocation placement (his order 2026-08-24): the box appears by the
        // cursor, not centered on the owner or the screen. The owner set above still
        // governs modality and z-order; only the position moves. When the cursor
        // cannot be read, the centered placement above stands as the fallback.
        Views.NearInvocationPlacement.Apply(box);

        box.ShowDialog();
        return box._choiceIndex;
    }

    /// <summary>
    /// A choice box as <see cref="ShowChoices"/> shows it, with one checkbox under the
    /// choices (ruling C165 eighth amendment, 2026-12-03, his "place a checkbox which allows
    /// them to decide if they want to intervene each time"). Returns the index of the choice
    /// clicked, or -1 when the box was dismissed any other way; <paramref name="isChecked"/>
    /// is the checkbox as it stood when the box closed.
    /// </summary>
    public static int ShowChoicesWithCheck(string message, string caption, Window? owner,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        string checkText, bool checkedAtFirst, out bool isChecked,
        string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.OptionSelection)
    {
        var box = BuildChoicesWithCheck(message, caption, choiceTexts, checkText, checkedAtFirst, out var check,
            cancelButtonText, mode);

        owner = LiveOwner(owner);
        if (owner != null)
        {
            box.Owner = owner;
        }
        else
        {
            box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        Views.NearInvocationPlacement.Apply(box);

        box.ShowDialog();
        isChecked = check.IsChecked == true;
        return box._choiceIndex;
    }

    /// <summary>The box <see cref="ShowChoicesWithCheck"/> shows, built and not shown (a
    /// picture probe draws it off screen); <paramref name="check"/> is its checkbox.</summary>
    internal static MessageBoxLite BuildChoicesWithCheck(string message, string caption,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        string checkText, bool checkedAtFirst, out System.Windows.Controls.CheckBox check,
        string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.OptionSelection)
    {
        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = caption ?? string.Empty,
            OkButtonText = cancelButtonText,
            Mode = mode,
        };

        box.ChoiceButtonsPanel.Visibility = Visibility.Visible;
        for (int i = 0; i < choiceTexts.Count; i++)
        {
            int index = i;
            var choiceButton = new System.Windows.Controls.Button
            {
                Content = choiceTexts[i],
                MinWidth = 220,
                Height = 26,
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 0, 12, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            choiceButton.Click += (_, __) =>
            {
                box._choiceIndex = index;
                box.TrySetDialogResult(true);
                box.Close();
            };
            box.ChoiceButtonsPanel.Children.Add(choiceButton);
        }
        // The checkbox, as the dialog's own "Don't show this message again" box looks.
        check = new System.Windows.Controls.CheckBox
        {
            Content = checkText,
            IsChecked = checkedAtFirst,
            Foreground = box.DontShowAgainCheckBox.Foreground,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 2),
            Tag = "Interactive",
        };
        box.ChoiceButtonsPanel.Children.Add(check);
        return box;
    }

    /// <summary>
    /// A choice box as <see cref="ShowChoices"/> shows it, whose first choice carries a drop
    /// list (ruling C215): one row reading [<paramref name="listChoiceText"/>] [the list]
    /// <paramref name="listUnitText"/>, then the plain choices. Returns the choice clicked (the
    /// row with the list is 0, the plain choices follow from 1), or -1 when the box was
    /// dismissed any other way, with the entry the list showed.
    /// </summary>
    public static (int Choice, int Entry) ShowChoicesWithList(string message, string caption, Window? owner,
        string listChoiceText, System.Collections.Generic.IReadOnlyList<string> listEntries, string listUnitText,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.OptionSelection)
    {
        var box = BuildChoicesWithList(message, caption, listChoiceText, listEntries, listUnitText, choiceTexts,
            out var list, cancelButtonText, mode);

        owner = LiveOwner(owner);
        if (owner != null) box.Owner = owner;
        else box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Views.NearInvocationPlacement.Apply(box);

        box.ShowDialog();
        return (box._choiceIndex, list.SelectedIndex);
    }

    /// <summary>The box <see cref="ShowChoicesWithList"/> shows, built and not shown;
    /// <paramref name="list"/> is its drop list, its first entry chosen.</summary>
    internal static MessageBoxLite BuildChoicesWithList(string message, string caption,
        string listChoiceText, System.Collections.Generic.IReadOnlyList<string> listEntries, string listUnitText,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        out Controls.DropList list,
        string cancelButtonText = "Cancel",
        MessageBoxLiteMode mode = MessageBoxLiteMode.OptionSelection)
    {
        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = caption ?? string.Empty,
            OkButtonText = cancelButtonText,
            Mode = mode,
        };
        box.ChoiceButtonsPanel.Visibility = Visibility.Visible;

        System.Windows.Controls.Button ChoiceButton(string text, int index)
        {
            var button = new System.Windows.Controls.Button
            {
                Content = text,
                Height = 26,
                Padding = new Thickness(12, 0, 12, 0),
            };
            button.Click += (_, __) =>
            {
                box._choiceIndex = index;
                box.TrySetDialogResult(true);
                box.Close();
            };
            return button;
        }

        list = new Controls.DropList
        {
            ItemsSource = listEntries,
            SelectedIndex = listEntries.Count > 0 ? 0 : -1,
            Width = 56,
            Height = 26,
            Margin = new Thickness(6, 0, 6, 0),
            Tag = "Interactive",
        };
        var row = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 6),
        };
        row.Children.Add(ChoiceButton(listChoiceText, 0));
        row.Children.Add(list);
        row.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = listUnitText,
            Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        box.ChoiceButtonsPanel.Children.Add(row);

        for (int i = 0; i < choiceTexts.Count; i++)
        {
            var button = ChoiceButton(choiceTexts[i], i + 1);
            button.MinWidth = 220;
            button.Margin = new Thickness(0, 0, 0, 6);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            box.ChoiceButtonsPanel.Children.Add(button);
        }
        return box;
    }

    /// <summary>
    /// A TITLELESS choice box whose last choice carries a number the user types (C126 fourth
    /// amendment, 2026-11-11, his "a titleless dialog that gives the option of working in
    /// amanuensis mode or trying seeds for X minutes, where X is a text box"): the message, the
    /// plain choices as full-width buttons, then one row reading
    /// [<paramref name="numberChoiceText"/>] [text box] <paramref name="numberUnitText"/>, and
    /// the dismiss button. Returns the choice clicked (the numbered row is index
    /// <c>choiceTexts.Count</c>), or -1 when dismissed, with the text box's content as typed.
    /// </summary>
    public static (int Choice, string NumberText) ShowChoicesWithNumber(string message, Window? owner,
        System.Collections.Generic.IReadOnlyList<string> choiceTexts,
        string numberChoiceText, string numberInitialText, string numberUnitText,
        string cancelButtonText = "Cancel")
    {
        var box = new MessageBoxLite
        {
            Message = message ?? string.Empty,
            Caption = string.Empty,
            OkButtonText = cancelButtonText,
            Mode = MessageBoxLiteMode.OptionSelection,
            ShowTitleBar = false,
        };

        box.ChoiceButtonsPanel.Visibility = Visibility.Visible;
        void Choose(int index)
        {
            box._choiceIndex = index;
            box.TrySetDialogResult(true);
            box.Close();
        }
        for (int i = 0; i < choiceTexts.Count; i++)
        {
            int index = i;
            var choiceButton = new System.Windows.Controls.Button
            {
                Content = choiceTexts[i],
                MinWidth = 220,
                Height = 26,
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 0, 12, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            choiceButton.Click += (_, __) => Choose(index);
            box.ChoiceButtonsPanel.Children.Add(choiceButton);
        }

        var numberBox = new System.Windows.Controls.TextBox
        {
            Text = numberInitialText ?? string.Empty,
            Width = 56,
            Height = 26,
            Margin = new Thickness(6, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Tag = "Interactive",
        };
        var numberButton = new System.Windows.Controls.Button
        {
            Content = numberChoiceText,
            Height = 26,
            Padding = new Thickness(12, 0, 12, 0),
        };
        numberButton.Click += (_, __) => Choose(choiceTexts.Count);
        var unit = new System.Windows.Controls.TextBlock
        {
            Text = numberUnitText,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD0, 0xD0, 0xD0)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 6),
        };
        row.Children.Add(numberButton);
        row.Children.Add(numberBox);
        row.Children.Add(unit);
        box.ChoiceButtonsPanel.Children.Add(row);

        owner = LiveOwner(owner);
        if (owner != null) box.Owner = owner;
        else box.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Views.NearInvocationPlacement.Apply(box);

        box.ShowDialog();
        return (box._choiceIndex, numberBox.Text ?? string.Empty);
    }
}
