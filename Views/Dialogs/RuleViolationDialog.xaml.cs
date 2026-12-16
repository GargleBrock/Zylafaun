using System.Windows;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The rule box's answer: whether the edit goes ahead (Override Rule, or Compensate Changed
/// Notes), whether the box's checkbox allowed every such change for the rest of the span
/// being edited (D390 seventeenth amendment), and whether a moved note is to be compensated
/// (D388 ninth amendment). A plain true or false is Override Rule or Follow Rule without the
/// checkbox.
/// </summary>
public readonly record struct RuleBoxAnswer(bool Override, bool AllowInSpan, bool Compensate = false)
{
    public static implicit operator RuleBoxAnswer(bool overrideRule) => new(overrideRule, false);

    /// <summary>Compensate Changed Notes: the move goes ahead, compensated.</summary>
    public static RuleBoxAnswer CompensateChangedNotes => new(true, false, true);
}

/// <summary>
/// The rule box (D390 eleventh amendment, 2026-10-22). When an edit would break a rule
/// in force — on the row staff, deleting or writing over a pitch class's only note — the
/// editor puts this up instead of refusing silently: one line saying why the rule
/// forbids it, and two buttons, FOLLOW RULE and OVERRIDE RULE. His words: "an absolutely
/// minimal message box should be put up. It explains why the operation was prohibited
/// under the rules and then gives you two options: a button for 'Follow Rule' and
/// 'Override Rule.'" Escape, Enter and the corner close all follow the rule. Its
/// checkbox (D390 seventeenth amendment, 2026-11-02) allows every such change in the span
/// being edited until the span is closed: "Otherwise every time you eliminate a row note,
/// it has to be approved." For an arrow key's move a third button stands, COMPENSATE
/// CHANGED NOTES (D388 ninth amendment, 2026-11-02): the note holding the pitch class the
/// moved note goes to takes the one it left, "thus keeping the row in balance."
/// </summary>
public partial class RuleViolationDialog : DialogLiteWindow
{
    /// <summary>True when he chose Override Rule or Compensate Changed Notes.</summary>
    public bool Overridden { get; private set; }

    /// <summary>True when he chose Compensate Changed Notes.</summary>
    public bool Compensated { get; private set; }

    public RuleViolationDialog()
    {
        InitializeComponent();
    }

    private void OverrideButton_Click(object sender, RoutedEventArgs e)
    {
        Overridden = true;
        DialogResult = true;
        Close();
    }

    private void CompensateButton_Click(object sender, RoutedEventArgs e)
    {
        Overridden = true;
        Compensated = true;
        DialogResult = true;
        Close();
    }

    /// <summary>
    /// Shows the box over <paramref name="owner"/> with <paramref name="reason"/> — one
    /// sentence, why the rule forbids the edit — and returns his answer: Override Rule or
    /// Follow Rule, and, with Override Rule, whether the checkbox was checked. With
    /// <paramref name="offerCompensation"/> the third button, Compensate Changed Notes,
    /// stands too (an arrow key's move).
    /// </summary>
    public static RuleBoxAnswer Show(Window? owner, string reason, bool offerCompensation = false)
    {
        var dlg = new RuleViolationDialog();
        if (owner != null) dlg.Owner = owner;
        else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.MessageText.Text = reason;
        if (offerCompensation) dlg.CompensateButton.Visibility = Visibility.Visible;
        dlg.ShowDialog();
        bool allow = dlg.Overridden && dlg.AllowInSpanCheck.IsChecked == true;
        return new RuleBoxAnswer(dlg.Overridden, allow, dlg.Compensated);
    }
}
