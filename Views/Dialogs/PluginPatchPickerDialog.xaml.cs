using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The Plugin Patch Picker (Settings menu). Lists the preset files of the
    /// plugins in <see cref="PluginPatchCatalog.Registry"/>, plays a highlighted
    /// patch on demand through <see cref="ClapPluginRenderer"/>, and stores the
    /// chosen patch's path in <see cref="SharedSettings.PluginPatchPath"/>.
    /// The dialog only picks; nothing here renders compositions.
    /// </summary>
    public partial class PluginPatchPickerDialog : DialogLiteWindow
    {
        private readonly SharedSettingsStore _settingsStore;
        private List<PluginPatchRecord> _allRecords = new();
        private List<PluginPatchRecord> _shownRecords = new();
        private bool _auditionRunning;

        public PluginPatchPickerDialog(SharedSettingsStore settingsStore)
        {
            _settingsStore = settingsStore;
            InitializeComponent();

            PluginList.ItemsSource = PluginPatchCatalog.Registry
                .Select(p => p.PluginName).ToList();
            PluginList.SelectedItemChanged += (_, _) => ReloadPlugin();
            CategoryList.SelectedItemChanged += (_, _) => FillPatchList();

            PluginList.SelectedIndex = 0;
            ReloadPlugin();
            PreselectStoredChoice();
        }

        private PluginPatchPlugin? SelectedPlugin =>
            PluginList.SelectedIndex >= 0 &&
            PluginList.SelectedIndex < PluginPatchCatalog.Registry.Count
                ? PluginPatchCatalog.Registry[PluginList.SelectedIndex]
                : null;

        private PluginPatchRecord? SelectedPatch =>
            PatchList.SelectedIndex >= 0 && PatchList.SelectedIndex < _shownRecords.Count
                ? _shownRecords[PatchList.SelectedIndex]
                : null;

        private static string CategoryKey(PluginPatchRecord record)
        {
            if (record.Source == PluginPatchSourceKind.Factory)
                return record.Category;
            string label = record.Source == PluginPatchSourceKind.User ? "User" : "Third-party";
            // A patch sitting directly in the scanned root carries the kind name
            // as its category already; avoid "User: User".
            return record.Category == record.Source.ToString()
                ? label
                : $"{label}: {record.Category}";
        }

        private void ReloadPlugin()
        {
            var plugin = SelectedPlugin;
            _allRecords = plugin is null ? new() : PluginPatchCatalog.Scan(plugin);

            var categories = _allRecords.Select(CategoryKey).Distinct().ToList();
            CategoryList.ItemsSource = categories;
            if (categories.Count > 0) CategoryList.SelectedIndex = 0;
            FillPatchList();
        }

        private void FillPatchList()
        {
            string? category = CategoryList.SelectedItem as string;
            _shownRecords = category is null
                ? new()
                : _allRecords.Where(r => CategoryKey(r) == category).ToList();
            PatchList.ItemsSource = _shownRecords.Select(r => r.DisplayName).ToList();
        }

        /// <summary>Reopens on the stored choice so the dialog shows what is set.</summary>
        private void PreselectStoredChoice()
        {
            string? stored = _settingsStore.Load().PluginPatchPath;
            if (stored is null) return;
            var record = _allRecords.FirstOrDefault(
                r => string.Equals(r.FullPath, stored, StringComparison.OrdinalIgnoreCase));
            if (record is null) return;
            CategoryList.SelectedItem = CategoryKey(record);
            FillPatchList();
            PatchList.SelectedIndex = _shownRecords.IndexOf(record);
            PatchList.ScrollIntoView(PatchList.SelectedItem);
        }

        private void Choose_Click(object sender, RoutedEventArgs e)
        {
            var patch = SelectedPatch;
            if (patch is null) return; // precondition unmet: the button does nothing

            var settings = _settingsStore.Load();
            settings.PluginPatchPath = patch.FullPath;
            _settingsStore.Save(settings);
            TraceLogger.LogInspectorEvent("ClapHost",
                $"plugin patch chosen: {patch.DisplayName} ({patch.FullPath})");
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private async void Audition_Click(object sender, RoutedEventArgs e) =>
            await AuditionAsync(withPressure: false);

        private async void AuditionPressure_Click(object sender, RoutedEventArgs e) =>
            await AuditionAsync(withPressure: true);

        private async Task AuditionAsync(bool withPressure)
        {
            var patch = SelectedPatch;
            var plugin = SelectedPlugin;
            if (patch is null || plugin is null || _auditionRunning) return;

            _auditionRunning = true;
            AuditionButton.IsEnabled = false;
            AuditionPressureButton.IsEnabled = false;
            try
            {
                var note = new ClapRenderNote(
                    0.05, 2.0, 60, 0, 0.8,
                    withPressure
                        ? new List<(double, double)> { (0.0, 0.0), (2.0, 1.0) }
                        : null);
                string wavPath = Path.Combine(
                    Path.GetTempPath(), $"zylafaun-patch-audition-{Guid.NewGuid():N}.wav");

                await Task.Run(() => ClapPluginRenderer.RenderToWav(
                    plugin.ClapPath, new[] { note }, 48000, wavPath,
                    tailSeconds: 1.0, presetPath: patch.FullPath, pcm16: true));

                // SoundPlayer copies the file into its buffer on Load, so the file
                // can be deleted right after Play returns.
                using (var player = new SoundPlayer(wavPath))
                {
                    player.Load();
                    player.Play();
                }
                try { File.Delete(wavPath); } catch { }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("ClapHost", $"audition failed: {ex.Message}");
                MessageBoxLite.Show(ex.Message, "Audition failed", this);
            }
            finally
            {
                _auditionRunning = false;
                AuditionButton.IsEnabled = true;
                AuditionPressureButton.IsEnabled = true;
            }
        }

        /// <summary>The chrome "?" opens this dialog's help page.</summary>
        protected override void OnHelpRequested() =>
            Zylafaun.Views.Help.HelpService.Show("plugin-patch-picker", this);
    }
}
