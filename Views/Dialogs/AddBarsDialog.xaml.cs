using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Services.Editing;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Modal DialogLite opened by a right-click on the piano roll's measure-number lane (ruling
/// D471, his order 2026-11-08): four lines — new bars before the clicked bar, after it, at
/// the beginning of the piece and at its end — each with a three-digit box that takes
/// whole numbers only, 0 by default. Add, at the far right, is greyed while every box reads
/// 0; a click on it closes the window with <see cref="Result"/> set, and the piano roll
/// adds the bars (<see cref="BarInsertion"/>) as one undo step.
/// </summary>
public partial class AddBarsDialog : DialogLiteWindow
{
    /// <summary>The four counts; valid only when DialogResult is true.</summary>
    public BarInsertion.Counts Result { get; private set; } = new(0, 0, 0, 0);

    /// <param name="barNumber">The bar right-clicked, for the title.</param>
    /// <param name="sectionName">The name of the sketch leaf holding that bar (D544), or null when
    /// the composition is undivided or this is the asset workspace: "at the beginning" and "at the
    /// end" are then those of the whole piece.</param>
    public AddBarsDialog(int barNumber, string? sectionName = null)
    {
        InitializeComponent();
        DialogTitle = $"Add bars (right-clicked bar {barNumber})";
        if (sectionName != null)
        {
            BeginningText.Text = $"new bar(s) at the beginning of {sectionName}.";
            EndText.Text = $"new bar(s) at the end of {sectionName}.";
            Zylafaun.Views.Help.HelpCard.SetText(BeginningBox,
                $"How many new, empty bars go in before the first bar of {sectionName}, the section of the sketch " +
                "holding the bar you right-clicked. 0 adds none. They belong to that section. The key, clef, time " +
                "signature and tempo at its start move to its new first bar.\n\nWhole numbers only, up to 999.");
            Zylafaun.Views.Help.HelpCard.SetText(EndBox,
                $"How many new, empty bars go in after the last bar of {sectionName}, the section of the sketch " +
                "holding the bar you right-clicked. 0 adds none. They belong to that section.\n\nWhole numbers only, up to 999.");
        }
        foreach (var box in Boxes)
        {
            box.PreviewTextInput += CountBox_PreviewTextInput;
            box.PreviewKeyDown += CountBox_PreviewKeyDown;
            box.TextChanged += (_, _) => AddButton.IsEnabled = Read().Any;
            box.GotKeyboardFocus += (_, _) => box.SelectAll();
            DataObject.AddPastingHandler(box, CountBox_Pasting);
        }
        Activated += (_, _) => { if (!Boxes.Any(b => b.IsKeyboardFocusWithin)) BeforeBox.Focus(); };
    }

    private TextBox[] Boxes => new[] { BeforeBox, AfterBox, BeginningBox, EndBox };

    /// <summary>The boxes as they read now; a blank box counts as 0.</summary>
    internal BarInsertion.Counts Read()
        => new(Count(BeforeBox), Count(AfterBox), Count(BeginningBox), Count(EndBox));

    /// <summary>The four boxes' text, for a caller filling them with no keyboard.</summary>
    internal void SetTexts(string before, string after, string beginning, string end)
    {
        BeforeBox.Text = before;
        AfterBox.Text = after;
        BeginningBox.Text = beginning;
        EndBox.Text = end;
    }

    internal bool AddEnabled => AddButton.IsEnabled;

    private static int Count(TextBox box)
        => int.TryParse(box.Text, out int n) ? BarInsertion.Clamp(n) : 0;

    private static bool AllDigits(string text) => text.Length > 0 && text.All(c => c >= '0' && c <= '9');

    /// <summary>Whole numbers only: anything but a digit is refused as it is typed.</summary>
    private void CountBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!AllDigits(e.Text)) e.Handled = true;
    }

    /// <summary>A paste is taken only when it is all digits.</summary>
    private void CountBox_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text || !AllDigits(text.Trim()))
            e.CancelCommand();
    }

    /// <summary>Enter does nothing here, and a space is not a digit.</summary>
    private void CountBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return or Key.Space) e.Handled = true;
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (TryAccept()) Close();
    }

    /// <summary>Keeps the counts and sets the dialog result true; false when every box reads 0.</summary>
    internal bool TryAccept()
    {
        var counts = Read();
        if (!counts.Any) return false;
        Result = counts;
        TrySetDialogResult(true);
        return true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Result = new(0, 0, 0, 0);
        TrySetDialogResult(false);
        Close();
    }

    /// <summary>The chrome "?" opens the piano roll's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("piano-roll", this);
}
