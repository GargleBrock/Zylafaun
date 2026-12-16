using System;
using System.Windows;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// DialogLite wrapper around <see cref="Controls.RestLengthEditorControl"/> — the
/// ISS-073 graded rest lengths. The suite-level editing surface now lives in the
/// Chant Suite Properties dialog's "Rest Lengths" drop bar; this dialog remains for
/// the per-unit override mode (opened from the Chant Unit properties dialog) and for
/// any caller that still wants suite editing in a window of its own.
/// Applies directly to the node on OK (mirrors <see cref="DynamicsDialog"/>).
/// </summary>
public partial class RestLengthDialog : DialogLiteWindow
{
    /// <summary>Suite mode: edit the concrete suite-default rest lengths.</summary>
    public RestLengthDialog(ChantSuiteNode suite)
    {
        InitializeComponent();
        Editor.InitializeForSuite(suite);
    }

    /// <summary>Unit mode: edit this unit's sparse override of the suite defaults.</summary>
    public RestLengthDialog(ChantUnitNode unit, ChantSuiteNode suite)
    {
        InitializeComponent();
        Editor.InitializeForUnit(unit, suite);
    }

    protected override void Accept()
    {
        if (!IsVisible) return;
        Editor.ApplyToNode();
        TrySetDialogResult(true);
        Close();
    }

    protected override void Cancel()
    {
        if (!IsVisible) return;
        TrySetDialogResult(false);
        Close();
    }

    private void OK_Click(object sender, RoutedEventArgs e) => Accept();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Cancel();
}
