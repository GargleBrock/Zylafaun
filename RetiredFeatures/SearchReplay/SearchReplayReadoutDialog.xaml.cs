namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The Search Replay's step-by-step readout, shown as a modeless DialogLite
/// beside the piano roll while a replay is loaded (ruling D41). The piano
/// roll's replay transport pushes each new readout line into it; closing it
/// only hides the text — the replay itself keeps running.
/// </summary>
public partial class SearchReplayReadoutDialog : DialogLiteWindow
{
    public SearchReplayReadoutDialog()
    {
        InitializeComponent();
    }

    /// <summary>Replace the readout line shown in the dialog.</summary>
    public void SetText(string text) => ReadoutText.Text = text;

    protected override void OnHelpRequested()
        => Help.HelpService.ShowForElement("search-replay", this, this);
}
