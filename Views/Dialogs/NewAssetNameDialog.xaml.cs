using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Modal DialogLite asking the name of an asset begun from the piano roll's Mode list,
/// Asset ▸ a kind (ruling D422). Continue, at the far right, is greyed while
/// the Name box is blank; a click on it checks the name with
/// <see cref="ViewModels.PianoRollViewModel.NewAssetNameRefusal"/> and, when the name is
/// refused, says why and keeps the window open with the name selected for retyping.
/// D475 (his order 2026-11-09, "When I open any of those Piano Roll asset creation
/// options, it should ask for a time signature and a key signature"): it also asks the
/// asset's time signature, from the meter library (4/4 first chosen), and its key, as the
/// signatures editor asks it (C major first chosen).
/// </summary>
public partial class NewAssetNameDialog : DialogLiteWindow
{
    private static readonly string[] Accidentals = { "♮", "♯", "♭" };

    /// <summary>
    /// The modes offered (D475 second amendment, his question 2026-11-13: "What happened to the
    /// modes?"): Major and Minor first, as before, then the seven church modes in their order
    /// on the white keys. The names are the key's mode names as <see cref="KeySignature.Mode"/>
    /// holds them. No plagal forms: an asset's saved key holds no ambitus.
    /// </summary>
    internal static readonly string[] Modes =
        { "Major", "Minor", "Ionian", "Dorian", "Phrygian", "Lydian", "Mixolydian", "Aeolian", "Locrian" };

    /// <summary>The chromatic spellings offered, in <see cref="ChromaticSpelling"/> order (D475 second amendment).</summary>
    private static readonly string[] Spellings = { "♭ Flats", "♯ Sharps" };

    /// <summary>The chosen chromatic spelling (D475 second amendment); valid only when DialogResult is true.</summary>
    public ChromaticSpelling AssetSpelling { get; private set; } = ChromaticSpelling.Flats;

    /// <summary>The chromatic spelling accepted last; null before the first acceptance. Kept while the program runs.</summary>
    internal static ChromaticSpelling? LastSpelling { get; set; }

    /// <summary>The Accidentals list's pick, for a test choosing with no mouse.</summary>
    internal ChromaticSpelling SpellingChoice
    {
        get => SpellingList.SelectedIndex == 1 ? ChromaticSpelling.Sharps : ChromaticSpelling.Flats;
        set => SpellingList.SelectedIndex = value == ChromaticSpelling.Sharps ? 1 : 0;
    }

    /// <summary>The accepted name, trimmed; valid only when DialogResult is true.</summary>
    public string AssetName { get; private set; } = string.Empty;

    /// <summary>The chosen meter (D475); valid only when DialogResult is true.</summary>
    public ZyMeter AssetMeter { get; private set; } = new ZyMeter(new TimeSignature(4, 4));

    /// <summary>The chosen key (D475); valid only when DialogResult is true.</summary>
    public KeySignature AssetKey { get; private set; } = new KeySignature(0, "Major");

    /// <summary>
    /// Shows a refusal to the user. A message box by default; a test replaces it to
    /// read the refusal without a modal window.
    /// </summary>
    internal Action<string> ShowRefusal { get; set; }

    /// <param name="kindName">The kind as the title names it ("motif", "idée fixe").</param>
    /// <param name="libraryMeters">The meters to offer; null takes the meter library
    /// (<see cref="MeterRegistry"/>). Tests pass their own.</param>
    public NewAssetNameDialog(string kindName, IEnumerable<ZyMeter>? libraryMeters = null)
    {
        InitializeComponent();
        DialogTitle = $"New {kindName}";
        ShowRefusal = refusal => MessageBoxLite.Show(refusal + " Enter another name.", "Name refused", this);
        // The box takes the keyboard whenever this window does: on opening, and again
        // when the refusal message closes, the refused name still selected for retyping.
        Activated += (_, _) => AssetNameBox.Focus();

        // D475 first amendment: the window opens on the time signature and key accepted
        // last in it while the program runs; 4/4 and C major the first time.
        var meters = MeterChoices(libraryMeters ?? MeterRegistry.Instance.GetAllMeters());
        MeterList.ItemsSource = meters;
        int lastMeter = LastMeterDisplay == null ? -1 : meters.FindIndex(c => c.Display == LastMeterDisplay);
        MeterList.SelectedIndex = lastMeter >= 0 ? lastMeter : Math.Max(0, meters.FindIndex(c =>
            c.Meter.Signature.BeatsPerMeasure == 4 && c.Meter.Signature.BeatUnit == 4));

        var (letter, alteration, mode) = LastKey ?? (Array.IndexOf(KeySignatureSpelling.Letters, "C"), 0, "Major");
        LetterList.ItemsSource = KeySignatureSpelling.Letters;
        AccidentalList.ItemsSource = Accidentals;
        ModeList.ItemsSource = Modes;
        ChooseKey(letter, alteration, mode);

        SpellingList.ItemsSource = Spellings;
        SpellingChoice = LastSpelling ?? ChromaticSpelling.Flats;
    }

    /// <summary>The time signature accepted last, by its shown name; null before the first
    /// acceptance (D475 first amendment). Kept while the program runs.</summary>
    internal static string? LastMeterDisplay { get; set; }

    /// <summary>The key accepted last — letter index into <see cref="KeySignatureSpelling.Letters"/>,
    /// alteration, mode name; null before the first acceptance (D475 first amendment).</summary>
    internal static (int Letter, int Alteration, string Mode)? LastKey { get; set; }

    /// <summary>
    /// The time-signature list: the library's meters, one entry per name as the
    /// signatures editor shows them, ordered by beat unit then beat count. A plain 4/4
    /// stands in it whatever the library holds.
    /// </summary>
    internal static List<MeterChoice> MeterChoices(IEnumerable<ZyMeter> library)
    {
        var list = new List<MeterChoice>();
        void Add(ZyMeter m)
        {
            string display = BarSignatureEditor.MeterDisplay(m);
            if (list.Any(c => c.Meter.Id == m.Id || c.Display == display)) return;
            list.Add(new MeterChoice(m, display));
        }
        foreach (var m in library ?? Enumerable.Empty<ZyMeter>()) Add(m);
        if (!list.Any(c => c.Meter.Signature.BeatsPerMeasure == 4 && c.Meter.Signature.BeatUnit == 4))
            Add(new ZyMeter(new TimeSignature(4, 4)));
        return list
            .OrderBy(c => c.Meter.Signature.BeatUnit)
            .ThenBy(c => c.Meter.Signature.BeatsPerMeasure)
            .ThenBy(c => c.Display, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The time-signature entries, for a test.</summary>
    internal IReadOnlyList<MeterChoice> MeterEntries
        => (IReadOnlyList<MeterChoice>)MeterList.ItemsSource;

    /// <summary>The time-signature list's pick, for a test choosing with no mouse.</summary>
    internal int MeterIndex
    {
        get => MeterList.SelectedIndex;
        set => MeterList.SelectedIndex = value;
    }

    /// <summary>The key lists' picks — letter index into <see cref="KeySignatureSpelling.Letters"/>,
    /// alteration −1/0/+1, minor or not — for a test choosing with no mouse.</summary>
    internal void ChooseKey(int letterIndex, int alteration, bool minor)
        => ChooseKey(letterIndex, alteration, minor ? "Minor" : "Major");

    /// <summary>As above, the mode by name (one of <see cref="Modes"/>; any other reads as Major).</summary>
    internal void ChooseKey(int letterIndex, int alteration, string mode)
    {
        LetterList.SelectedIndex = letterIndex;
        AccidentalList.SelectedIndex = alteration switch { 1 => 1, -1 => 2, _ => 0 };
        ModeList.SelectedIndex = Math.Max(0, Array.IndexOf(Modes, mode));
    }

    /// <summary>The mode the mode list names now.</summary>
    private string ChosenMode() => Modes[Math.Max(0, ModeList.SelectedIndex)];

    /// <summary>The key the three lists name now.</summary>
    private KeySignature ChosenKey()
    {
        int letter = Math.Max(0, LetterList.SelectedIndex);
        int alteration = AccidentalList.SelectedIndex switch { 1 => 1, 2 => -1, _ => 0 };
        return KeySignatureSpelling.KeyOf(letter, alteration, ChosenMode());
    }

    /// <summary>The Name box's text, for a caller filling it with no keyboard.</summary>
    internal string NameText
    {
        get => AssetNameBox.Text;
        set => AssetNameBox.Text = value;
    }

    private void AssetNameBox_TextChanged(object sender, TextChangedEventArgs e)
        => ContinueButton.IsEnabled = !string.IsNullOrWhiteSpace(AssetNameBox.Text);

    /// <summary>Enter does nothing here: only the Continue button goes on.</summary>
    private void AssetNameBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return) e.Handled = true;
    }

    private void ContinueButton_Click(object sender, RoutedEventArgs e)
    {
        if (TryAccept()) Close();
    }

    /// <summary>
    /// Checks the Name box. An accepted name is kept in <see cref="AssetName"/> and the
    /// dialog result set true; a refused one is shown through <see cref="ShowRefusal"/>
    /// and selected in the box, and the window stays open.
    /// </summary>
    internal bool TryAccept()
    {
        string? refusal = ViewModels.PianoRollViewModel.NewAssetNameRefusal(AssetNameBox.Text);
        if (refusal != null)
        {
            ShowRefusal(refusal);
            AssetNameBox.SelectAll();
            return false;
        }

        AssetName = AssetNameBox.Text.Trim();
        if (MeterList.SelectedItem is MeterChoice meter)
        {
            AssetMeter = meter.Meter;
            LastMeterDisplay = meter.Display;
        }
        AssetKey = ChosenKey();
        LastKey = (Math.Max(0, LetterList.SelectedIndex),
                   AccidentalList.SelectedIndex switch { 1 => 1, 2 => -1, _ => 0 },
                   ChosenMode());
        AssetSpelling = SpellingChoice;
        LastSpelling = AssetSpelling;
        TrySetDialogResult(true);
        return true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        AssetName = string.Empty;
        TrySetDialogResult(false);
        Close();
    }

    /// <summary>The chrome "?" opens the piano roll's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("piano-roll", this);
}
