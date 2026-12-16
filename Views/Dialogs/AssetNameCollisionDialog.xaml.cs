using System.Windows;

namespace Zylafaun.Views.Dialogs;

public enum AssetNameCollisionChoice
{
    /// <summary>Abort the save so the user can type a different name.</summary>
    Cancel,
    /// <summary>Overwrite the existing asset of the same name.</summary>
    Overwrite,
    /// <summary>Save under the suggested sequenced name (name-N).</summary>
    SaveSequenced,
}

public partial class AssetNameCollisionDialog : DialogLiteWindow
{
    public AssetNameCollisionChoice Choice { get; private set; } = AssetNameCollisionChoice.Cancel;

    public AssetNameCollisionDialog()
    {
        InitializeComponent();
    }

    private void SequencedButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = AssetNameCollisionChoice.SaveSequenced;
        DialogResult = true;
        Close();
    }

    private void OverwriteButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = AssetNameCollisionChoice.Overwrite;
        DialogResult = true;
        Close();
    }

    /// <summary>
    /// Prompts when a save would collide with an existing asset name. Offers saving
    /// under <paramref name="suggestedName"/> (the next free sequenced name), overwriting,
    /// or cancelling to rename. Returns the user's choice (Cancel on close/Esc).
    /// </summary>
    public static AssetNameCollisionChoice Show(Window? owner, string existingName, string suggestedName)
    {
        var dlg = new AssetNameCollisionDialog();
        dlg.MessageText.Text =
            $"An asset named \"{existingName}\" already exists.\n\n" +
            $"Save as \"{suggestedName}\", overwrite the existing one, or cancel to enter a different name.";
        dlg.SequencedButton.Content = $"Save as \"{suggestedName}\"";

        if (owner != null)
        {
            dlg.Owner = owner;
        }
        else
        {
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dlg.ShowDialog();
        return dlg.Choice;
    }
}
