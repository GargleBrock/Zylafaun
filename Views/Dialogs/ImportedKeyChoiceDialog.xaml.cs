using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// D403 second amendment (his ruling 2026-10-26: "1b. But the user needs to be notified of
/// each of these decisions so they can act on it and choose a different key if they know
/// better"). Lists every voice of an imported MIDI file whose own track named keys other
/// than the file's, with both readings, how many of the voice's notes fit each, and a drop
/// list choosing the keys the voice is given — starting at the import's choice. The window
/// only collects the choices; the caller applies them through
/// <see cref="MidiFileImporter.ApplyKeyChoice"/>.
/// </summary>
public partial class ImportedKeyChoiceDialog : DialogLiteWindow
{
    /// <summary>The drop list's entries, in this order: index 0 the file's keys, 1 the track's.</summary>
    public const string FileKeysEntry = "The file's keys";
    public const string TrackKeysEntry = "Its track's keys";

    private readonly IReadOnlyList<ImportedKeyChoice> _choices;
    private readonly List<DropList> _lists = new();

    public ImportedKeyChoiceDialog(Composition composition, IReadOnlyList<ImportedKeyChoice> choices)
    {
        InitializeComponent();
        _choices = choices;
        BuildTable(composition);
    }

    /// <summary>
    /// After the green check: for each voice in the order given, true where the file's
    /// keys are chosen. Null when the window was closed with the red X.
    /// </summary>
    public IReadOnlyList<bool>? UseFileKeys { get; private set; }

    /// <summary>
    /// Shows the window over <paramref name="owner"/> and returns, for each voice, true
    /// where the file's keys are chosen — or null when the red X closed it, which keeps
    /// the import's choices.
    /// </summary>
    public static IReadOnlyList<bool>? Show(Window? owner, Composition composition, IReadOnlyList<ImportedKeyChoice> choices)
    {
        var dlg = new ImportedKeyChoiceDialog(composition, choices);
        if (owner != null) dlg.Owner = owner;
        else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.ShowDialog();
        return dlg.UseFileKeys;
    }

    protected override void Accept()
    {
        var picks = new List<bool>(_lists.Count);
        for (int i = 0; i < _lists.Count; i++)
            picks.Add(_lists[i].SelectedIndex == 0);
        UseFileKeys = picks;
        base.Accept();
    }

    /// <summary>The chrome "?" opens this window's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("midi-import-keys", this);

    private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4));
    private static readonly Brush CountBrush = new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA));

    private void BuildTable(Composition composition)
    {
        string[] headers = { "Voice", "Its track's keys", "Notes fitting", "The file's keys", "Notes fitting", "Keys to use" };
        foreach (var _ in headers)
            Table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < headers.Length; c++)
            Place(new TextBlock { Text = headers[c], FontWeight = FontWeights.Bold, Foreground = TextBrush }, 0, c);

        for (int i = 0; i < _choices.Count; i++)
        {
            var choice = _choices[i];
            int row = i + 1;
            Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Place(new TextBlock { Text = choice.VoiceName, Foreground = TextBrush }, row, 0);
            Place(KeysText(MidiFileImporter.DescribeKeys(composition, choice.TrackKeys)), row, 1);
            Place(new TextBlock { Text = $"{choice.NotesFittingTrackKeys} of {choice.NoteCount}", Foreground = CountBrush }, row, 2);
            Place(KeysText(MidiFileImporter.DescribeKeys(composition, choice.FileKeys)), row, 3);
            Place(new TextBlock { Text = $"{choice.NotesFittingFileKeys} of {choice.NoteCount}", Foreground = CountBrush }, row, 4);

            var list = new DropList { Width = 112, Height = 22, FontSize = 11, VerticalAlignment = VerticalAlignment.Top };
            list.Items.Add(FileKeysEntry);
            list.Items.Add(TrackKeysEntry);
            list.SelectedIndex = choice.FileKeysApplied ? 0 : 1;
            Help.HelpCard.SetTitle(list, $"Keys to use — {choice.VoiceName}");
            Help.HelpCard.SetText(list,
                $"Which keys the voice {choice.VoiceName} is given, as key-signature markers in its own channel, when the green check at the top right is clicked.\n\n" +
                $"{FileKeysEntry}: the keys in the column The file's keys on this row. {TrackKeysEntry}: the keys in the column Its track's keys on this row.\n\n" +
                $"The list starts at the import's choice: the keys more of this voice's notes fit ({(choice.FileKeysApplied ? FileKeysEntry : TrackKeysEntry)} here). " +
                "The red X keeps the import's choice on every row. A key other than these two is set after the piece opens, by editing the voice's key-signature marker.");
            Help.HelpCard.SetIsGenerated(list, true);
            Help.HelpCard.SetSuppressionKey(list, "ImportedKeyChoiceDialog.KeysToUse");
            _lists.Add(list);
            Place(list, row, 5);
        }
    }

    private static TextBlock KeysText(string text) =>
        new() { Text = text, Foreground = TextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 240 };

    private void Place(FrameworkElement element, int row, int column)
    {
        element.Margin = new Thickness(0, 0, column == 5 ? 0 : 14, 6);
        if (element is TextBlock) element.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Table.Children.Add(element);
    }
}
