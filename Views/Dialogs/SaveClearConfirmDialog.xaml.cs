using System.Windows;

namespace Zylafaun.Views.Dialogs;

public enum SaveClearChoice
{
    Cancel,
    SaveAndClear,
    ClearWithoutSave,
}

public partial class SaveClearConfirmDialog : DialogLiteWindow
{
    public SaveClearChoice Choice { get; private set; } = SaveClearChoice.Cancel;

    public SaveClearConfirmDialog()
    {
        InitializeComponent();
    }

    /// <summary>A quarter of the screen wide, as tall as the text, as every message box
    /// (D427).</summary>
    protected override void OnSourceInitialized(System.EventArgs e)
    {
        MessageBoxWidth.Apply(this);
        base.OnSourceInitialized(e);
    }

    private void SaveAndClearButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = SaveClearChoice.SaveAndClear;
        DialogResult = true;
        Close();
    }

    private void ClearNotSaveButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = SaveClearChoice.ClearWithoutSave;
        DialogResult = true;
        Close();
    }

    public static SaveClearChoice Show(
        Window? owner,
        string? message = null,
        string? title = null,
        string? saveLabel = null,
        string? discardLabel = null,
        string? saveToolTip = null,
        string? discardToolTip = null,
        string? cancelToolTip = null)
    {
        var dlg = new SaveClearConfirmDialog();
        if (owner != null)
        {
            dlg.Owner = owner;
        }
        else
        {
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        // Optional per-call wording; defaults preserve the chant-clear phrasing.
        if (message != null) dlg.MessageText.Text = message;
        if (title != null) dlg.DialogTitle = title;
        if (saveLabel != null) dlg.SaveAndClearButton.Content = saveLabel;
        if (discardLabel != null) dlg.ClearNotSaveButton.Content = discardLabel;

        // The three buttons do different things in each caller's wording, so each
        // caller supplies its own tooltips. Keep them to twelve words or fewer —
        // longer text becomes an help card instead (D105).
        if (saveToolTip != null) dlg.SaveAndClearButton.ToolTip = saveToolTip;
        if (discardToolTip != null) dlg.ClearNotSaveButton.ToolTip = discardToolTip;
        if (cancelToolTip != null) dlg.CancelButton.ToolTip = cancelToolTip;

        dlg.ShowDialog();
        return dlg.Choice;
    }
}
