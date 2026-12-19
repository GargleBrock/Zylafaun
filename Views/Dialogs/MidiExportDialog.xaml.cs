using System.Windows;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Dialogs;

public partial class MidiExportDialog : DialogLiteWindow
{
    private readonly IReadOnlyList<MidiExporter.ExportNote> _notes;

    /// <summary>
    /// The piece's title, signatures and voice names, written into the file's first
    /// track and each voice's track (D402), and the message each voice's aftertouch is
    /// written as (D281 tenth amendment); null writes the tracks with no title,
    /// signatures or names, and aftertouch as key pressure.
    /// </summary>
    private readonly MidiExporter.ExportLayout? _layout;

    public MidiExportDialog(
        IReadOnlyList<MidiExporter.ExportNote> notes,
        int tempoBpm,
        string sourceLabel,
        MidiExporter.ExportLayout? layout = null)
    {
        InitializeComponent();

        DialogTitle = "Export MIDI";
        _notes = notes;
        _layout = layout;

        SourceLabel.Text = sourceLabel;
        NoteCountLabel.Text = notes.Count.ToString();
        TempoBox.Text = tempoBpm.ToString();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new HouseFileDialog(HouseFileDialogKind.Save)
        {
            Title = "Export MIDI File",
            Filter = "MIDI Files (*.mid)|*.mid|All Files (*.*)|*.*",
            DefaultExt = ".mid",
            FileName = "export.mid"
        };

        if (dlg.ShowDialog(this) == true)
        {
            FilePathBox.Text = dlg.FileName;
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FilePathBox.Text))
        {
            StatusLabel.Text = "Choose a file path.";
            return;
        }

        if (!int.TryParse(TempoBox.Text, out int tempo) || tempo < 1 || tempo > 600)
        {
            StatusLabel.Text = "Tempo must be 1–600 BPM.";
            return;
        }

        if (_notes.Count == 0)
        {
            StatusLabel.Text = "No notes to export.";
            return;
        }

        try
        {
            int voiceTracks = MidiExporter.Export(FilePathBox.Text, _notes, tempo, _layout);
            StatusLabel.Text = $"Exported {_notes.Count} notes.";
            TraceLogger.LogInspectorEvent("MidiExport",
                $"Exported {_notes.Count} notes to {System.IO.Path.GetFileName(FilePathBox.Text)}: the piece's track and {voiceTracks} voice track(s).");
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Error: {ex.Message}";
        }
    }
}
