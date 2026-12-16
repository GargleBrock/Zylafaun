using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs;

/// <summary>What the user entered for one voice in <see cref="ImportedVoicesDialog"/>.</summary>
/// <param name="Instrument">The text in its Instrument box: the voice's name and its instrument's name, both (D411 third amendment).</param>
/// <param name="KeyLetter">The key chosen in its Key list: letter 0 = C … 6 = B.</param>
/// <param name="KeyAlteration">The key's alteration: −1 flat, +1 sharp, 0 natural.</param>
public sealed record ImportedVoiceEntry(string Instrument, int KeyLetter, int KeyAlteration);

/// <summary>
/// D411 and its amendments, D412's first amendment and D407 (his rulings 2026-10-25 to
/// 2026-10-28: "If there is no instrument information for staff, the user should have the
/// opportunity to enter it themselves"; "I definitely need the instruments transposition
/// key"; "Let's get this pared down to just what the user needs to see"). Lists every voice
/// of an imported MIDI file in four columns: its MIDI channel; the General MIDI sound number
/// the file selects for it, 1 to 128 as the General MIDI list counts, the sound's name in its
/// tooltip; an Instrument box, starting with the file's track name where that names the staff,
/// else with the name the import made from the voice's sound (D411 fourth amendment), else
/// empty, whose text becomes both the voice's name and its instrument's name;
/// and the key the instrument is in, starting at what the track's name says ("Corno 1 in Eb":
/// E♭), C otherwise. The opened file's name follows the title. The window only collects the
/// entries; the caller applies them through <see cref="MidiFileImporter.RenameVoice"/> and
/// <see cref="MidiFileImporter.SetVoiceInstrument"/>.
/// </summary>
public partial class ImportedVoicesDialog : DialogLiteWindow
{
    private readonly IReadOnlyList<ImportedVoice> _voices;
    private readonly List<TextBox> _instrumentBoxes = new();
    private readonly List<DropList> _keyLists = new();

    /// <param name="fileName">The opened file's name, shown after the title; null or empty shows the title alone.</param>
    public ImportedVoicesDialog(IReadOnlyList<ImportedVoice> voices, string? fileName = null)
    {
        InitializeComponent();
        if (!string.IsNullOrWhiteSpace(fileName)) DialogTitle = $"{DialogTitle}: {fileName}";
        _voices = voices;
        BuildTable();
    }

    /// <summary>
    /// After the green check: what each voice's row holds, in the order given. Null when
    /// the window was closed with the red X.
    /// </summary>
    public IReadOnlyList<ImportedVoiceEntry>? Entries { get; private set; }

    /// <summary>
    /// Shows the window over <paramref name="owner"/> and returns what each voice's row
    /// holds — or null when the red X closed it, which keeps the import's names and gives
    /// no voice an instrument.
    /// </summary>
    public static IReadOnlyList<ImportedVoiceEntry>? Show(Window? owner, IReadOnlyList<ImportedVoice> voices, string? fileName = null)
    {
        var dlg = new ImportedVoicesDialog(voices, fileName);
        if (owner != null) dlg.Owner = owner;
        else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.ShowDialog();
        return dlg.Entries;
    }

    protected override void Accept()
    {
        var entries = new List<ImportedVoiceEntry>(_voices.Count);
        for (int i = 0; i < _voices.Count; i++)
        {
            var key = KeySignatureMarkerDialog.TonicNames[Math.Clamp(_keyLists[i].SelectedIndex, 0, KeySignatureMarkerDialog.TonicNames.Length - 1)];
            entries.Add(new ImportedVoiceEntry(_instrumentBoxes[i].Text, key.Letter, key.Alteration));
        }
        Entries = entries;
        base.Accept();
    }

    /// <summary>The chrome "?" opens this window's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("midi-import-voices", this);

    private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4));
    private static readonly Brush QuietBrush = new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA));

    private const int LastColumn = 3;

    /// <summary>
    /// What each voice's Instrument box starts with (D411 third amendment, his "2b 1"): the
    /// file's track name where it names the staff (<see cref="MidiFileImporter.NamesAStaff"/>);
    /// where the file leaves the voice unnamed, the name the import made from its General
    /// MIDI sound ("French Horn 1", D411 fourth amendment); empty otherwise (a placeholder
    /// track name with an instrument name, or no sound either). Two boxes that would start
    /// alike get a number after the second ("Flauto 2").
    /// </summary>
    internal static IReadOnlyList<string> StartingInstruments(IReadOnlyList<ImportedVoice> voices)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var starts = new List<string>(voices.Count);
        foreach (var voice in voices)
        {
            string start = MidiFileImporter.NamesAStaff(voice.TrackName) ? voice.TrackName!.Trim()
                         : voice.NamedFromSound ? voice.Name
                         : string.Empty;
            if (start.Length > 0)
            {
                string baseName = start;
                for (int n = 2; !used.Add(start); n++) start = $"{baseName} {n}";
            }
            starts.Add(start);
        }
        return starts;
    }

    private void BuildTable()
    {
        string[] headers = { "MIDI channel", "Gen MIDI", "Instrument", "Key" };
        foreach (var _ in headers)
            Table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < headers.Length; c++)
            Place(new TextBlock { Text = headers[c], FontWeight = FontWeights.Bold, Foreground = TextBrush }, 0, c);

        var starts = StartingInstruments(_voices);
        for (int i = 0; i < _voices.Count; i++)
        {
            var voice = _voices[i];
            int row = i + 1;
            Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Place(new TextBlock { Text = voice.MidiChannel.ToString(), Foreground = TextBrush, HorizontalAlignment = HorizontalAlignment.Center }, row, 0);

            // The General MIDI list counts its sounds from 1; the file stores them from 0.
            var program = new TextBlock
            {
                Text = voice.Program is int p ? (p + 1).ToString() : string.Empty,
                Foreground = QuietBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            if (voice.ProgramName != null) program.ToolTip = voice.ProgramName;
            Place(program, row, 1);

            var instrumentBox = new TextBox { Text = starts[i], Width = 200, Height = 22, FontSize = 12, AcceptsReturn = false };
            Help.HelpCard.SetTitle(instrumentBox, $"Instrument — MIDI channel {voice.MidiChannel}");
            Help.HelpCard.SetText(instrumentBox,
                "The instrument this voice is written for, for example Corno 1. It becomes the voice's name — on the roll, in the Notation tab, and as its track's name when the piece is exported — and is kept with the voice as its instrument, together with the key in the Key list on this row.\n\n" +
                (starts[i].Length == 0
                    ? "It starts empty: the file gives this track no name, or only a number. "
                    : MidiFileImporter.NamesAStaff(voice.TrackName)
                        ? $"It starts as the file's track name, “{voice.TrackName!.Trim()}”. "
                        : $"It starts as the name of the General MIDI sound the file selects for it, “{voice.ProgramName}”: the file gives this track no name. ") +
                "It is written when the green check at the top right is clicked; the red X keeps the names the import made and gives no voice an instrument. " +
                $"A box left empty keeps the name the import made, {voice.Name}, and gives the instrument no name.");
            Help.HelpCard.SetIsGenerated(instrumentBox, true);
            Help.HelpCard.SetSuppressionKey(instrumentBox, "ImportedVoicesDialog.Instrument");
            _instrumentBoxes.Add(instrumentBox);
            Place(instrumentBox, row, 2);

            var keyList = new DropList { Width = 52, Height = 22, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            foreach (var (letter, alteration) in KeySignatureMarkerDialog.TonicNames)
                keyList.Items.Add(new KeySignature(letter, alteration, "Major").TonicName);
            int start = voice.KeyFromName is VoiceInstrument read
                ? Array.FindIndex(KeySignatureMarkerDialog.TonicNames, t => t.Letter == read.KeyLetter && t.Alteration == read.KeyAlteration)
                : 0;
            keyList.SelectedIndex = Math.Max(0, start);
            Help.HelpCard.SetTitle(keyList, $"Key — MIDI channel {voice.MidiChannel}");
            Help.HelpCard.SetText(keyList,
                "The key this voice's instrument is in: the note it sounds when it plays a written C. B♭ for a clarinet in B♭, G for a horn in G, C for an instrument that sounds as written.\n\n" +
                (voice.KeyFromName is VoiceInstrument fromName
                    ? $"It starts at {fromName.KeyName}, read from the track's name in the file, “{voice.TrackName}”. "
                    : "It starts at C: the track's name in the file says no key. ") +
                "It is kept with the voice when the green check at the top right is clicked; the red X gives no voice an instrument. " +
                "The voice's notes are not changed by it: they stay at the pitch the file gives.");
            Help.HelpCard.SetIsGenerated(keyList, true);
            Help.HelpCard.SetSuppressionKey(keyList, "ImportedVoicesDialog.Key");
            _keyLists.Add(keyList);
            Place(keyList, row, 3);
        }
    }

    private void Place(FrameworkElement element, int row, int column)
    {
        element.Margin = new Thickness(0, 0, column == LastColumn ? 0 : 14, 6);
        element.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Table.Children.Add(element);
    }
}
