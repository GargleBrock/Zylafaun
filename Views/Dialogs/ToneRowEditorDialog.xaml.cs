using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace Zylafaun.Views.Dialogs
{
    public partial class ToneRowEditorDialog : Window
    {
        public ImmutableArray<int> ToneRow { get; private set; } = ImmutableArray<int>.Empty;
        public int? OriginPc { get; private set; }

        public ToneRowEditorDialog(int? originPc = null, ImmutableArray<int>? toneRow = null)
        {
            InitializeComponent();

            if (originPc is >= 0 and <= 11)
                OriginPcTextBox.Text = originPc.Value.ToString();

            if (toneRow.HasValue && !toneRow.Value.IsDefaultOrEmpty)
                RowTextBox.Text = string.Join(" ", toneRow.Value);
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseOriginPc(OriginPcTextBox.Text, out var originPc, out var originError))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(originError, "Invalid origin", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TryParseToneRow(RowTextBox.Text, out var row, out var rowError))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(rowError, "Invalid tone row", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            OriginPc = originPc;
            ToneRow = row;
            DialogResult = true;
            Close();
        }

        private static bool TryParseOriginPc(string? text, out int? originPc, out string error)
        {
            originPc = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(text))
                return true;

            if (!int.TryParse(text.Trim(), out var pc) || pc is < 0 or > 11)
            {
                error = "Origin PC must be blank or an integer 0–11.";
                return false;
            }

            originPc = pc;
            return true;
        }

        private static bool TryParseToneRow(string? text, out ImmutableArray<int> row, out string error)
        {
            row = ImmutableArray<int>.Empty;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(text))
            {
                error = "Tone row cannot be empty.";
                return false;
            }

            var parts = Regex.Split(text.Trim(), @"[\s,;]+")
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();

            if (parts.Length != 12)
            {
                error = "Tone row must have exactly 12 pitch classes.";
                return false;
            }

            var tmp = new int[12];
            var seen = new bool[12];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], out var pc) || pc is < 0 or > 11)
                {
                    error = "Tone row entries must be integers 0–11.";
                    return false;
                }

                if (seen[pc])
                {
                    error = $"Tone row cannot contain duplicates. Pitch class {pc} appears more than once.";
                    return false;
                }

                seen[pc] = true;
                tmp[i] = pc;
            }

            row = tmp.ToImmutableArray();
            return true;
        }
    }
}
