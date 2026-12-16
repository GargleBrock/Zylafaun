using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// DialogLite wrapper around <see cref="Controls.DynamicsEditorControl"/>. The
/// suite-level editing surface now lives in the Chant Suite Properties dialog's
/// "Dynamics" drop bar; this dialog remains for the per-unit override mode (opened
/// from the Chant Unit properties dialog). PianoRollView listens for
/// <see cref="IntensityApplyRequested"/> and recomputes the velocity envelope across
/// every chant unit when the user accepts.
/// </summary>
public partial class DynamicsDialog : DialogLiteWindow
{
    public static event Func<ChantSuiteNode, Task>? IntensityApplyRequested;

    /// <summary>
    /// Lets callers (e.g. the suite-props dialog) raise <see cref="IntensityApplyRequested"/>
    /// after this dialog has already closed. Subscribers run their compute on a
    /// worker; the returned task completes when the resulting velocity writes
    /// have been applied so the caller can hide its spinner.
    /// </summary>
    public static Task RaiseIntensityApplyRequestedAsync(ChantSuiteNode suite)
    {
        var handlers = IntensityApplyRequested;
        if (handlers == null) return Task.CompletedTask;
        var tasks = handlers.GetInvocationList()
            .Cast<Func<ChantSuiteNode, Task>>()
            .Select(h => h(suite));
        return Task.WhenAll(tasks);
    }

    /// <summary>
    /// True when OK was clicked and at least one of the dynamics fields actually
    /// changed. Lets the caller skip the recompute on no-op OKs.
    /// </summary>
    public bool HasChanges { get; private set; }

    /// <summary>Suite-level dialog: edits the suite's dynamics fields directly.</summary>
    public DynamicsDialog(ChantSuiteNode suite)
    {
        InitializeComponent();
        Editor.InitializeForSuite(suite);
    }

    /// <summary>
    /// Unit-level dialog: displays effective values (override ?? suite). On OK, each
    /// field the user actually changed becomes an override on the unit; untouched
    /// fields keep their existing override state (so inherited stays inherited).
    /// </summary>
    public DynamicsDialog(ChantUnitNode unit, ChantSuiteNode suite)
    {
        InitializeComponent();
        Editor.InitializeForUnit(unit, suite);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        HasChanges = Editor.ApplyToNode();

        // The IntensityApplyRequested recompute is heavy; let the caller dispatch
        // it after this dialog has visually closed so the user sees an instant
        // dismiss + a spinner instead of a frozen OK button.
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
