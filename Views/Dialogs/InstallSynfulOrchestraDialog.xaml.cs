using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Tools ▸ SynfulOrchestra ▸ Install SynfulOrchestra (ruling D609). Shows whether
    /// SynfulOrchestra is on this computer and installs it at a press of Install; the work is
    /// <see cref="SynfulOrchestraInstaller"/>'s. Modeless, so that the program can be used while
    /// the web browser downloads.
    /// </summary>
    public partial class InstallSynfulOrchestraDialog : DialogLiteWindow
    {
        private readonly SynfulOrchestraInstaller _installer;
        private CancellationTokenSource? _wait;
        private bool _closed;

        public InstallSynfulOrchestraDialog() : this(new SynfulOrchestraInstaller()) { }

        internal InstallSynfulOrchestraDialog(SynfulOrchestraInstaller installer)
        {
            _installer = installer;
            InitializeComponent();
            ProductText.Text = $"SynfulOrchestra {SynfulOrchestraInstaller.Version}";
            StatusText.Text = StandingStatus();
        }

        protected override bool IsSingleInstance => true;

        /// <summary>The installation going on, for a test to wait for.</summary>
        internal Task Installation { get; private set; } = Task.CompletedTask;

        private string StandingStatus() => _installer.FindPlugin() != null ? "Installed" : "Not installed";

        private void Install_Click(object sender, RoutedEventArgs e) => Installation = InstallAsync(null);

        private void ChooseFile_Click(object sender, RoutedEventArgs e)
        {
            var files = new HouseFileDialog(HouseFileDialogKind.Open)
            {
                Title = "Choose the SynfulOrchestra Download",
                Filter = "SynfulOrchestra download (*.zip)|*.zip",
                RemembersFolders = false,
            };
            if (files.ShowDialog(this) == true) Installation = InstallAsync(files.FileName);
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        /// <param name="chosenArchive">The file to install from, or null to use the Downloads folder.</param>
        private async Task InstallAsync(string? chosenArchive)
        {
            _wait?.Cancel(); // a file chosen while the download is waited for takes its place
            using var wait = new CancellationTokenSource();
            _wait = wait;
            try
            {
                var result = await _installer.InstallAsync(chosenArchive, AcceptUnknownFile, ShowStep, wait.Token);
                if (!_closed) ShowResult(result, chosenArchive);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("SynfulOrchestra", $"not installed: {ex.Message}");
                if (_closed) return;
                StatusText.Text = StandingStatus();
                MessageBoxLite.Show(ex.Message, "SynfulOrchestra was not installed", this);
            }
            finally
            {
                if (ReferenceEquals(_wait, wait))
                {
                    _wait = null;
                    InstallButton.IsEnabled = ChooseFileButton.IsEnabled = true;
                }
            }
        }

        private void ShowStep(SynfulInstallStep step)
        {
            StatusText.Text = step switch
            {
                SynfulInstallStep.WaitingForDownload => "Waiting for the download in your web browser",
                SynfulInstallStep.CheckingFile => "Checking the file",
                _ => "Synful's setup is running",
            };
            InstallButton.IsEnabled = false;
            // The browser may have saved the file where it is not looked for.
            ChooseFileButton.IsEnabled = step == SynfulInstallStep.WaitingForDownload;
        }

        private void ShowResult(SynfulInstallResult result, string? chosenArchive)
        {
            StatusText.Text = result == SynfulInstallResult.SetupCancelled ? "Setup cancelled" : StandingStatus();
            string? message = result switch
            {
                SynfulInstallResult.SetupFailed =>
                    $"Synful's setup ended with an error (code {_installer.SetupExitCode}).",
                SynfulInstallResult.PluginNotFound =>
                    "Synful's setup has ended, but its VST3 plug-in is not in\n" + _installer.Vst3Folder,
                SynfulInstallResult.NoSetupInFile =>
                    $"\"{Path.GetFileName(chosenArchive)}\" does not hold the SynfulOrchestra setup.\n\n"
                    + $"The file to choose is {SynfulOrchestraInstaller.ArchiveName}.",
                _ => null,
            };
            if (message != null) MessageBoxLite.Show(message, "SynfulOrchestra was not installed", this);
        }

        /// <summary>Asks before a setup is started from a file that is not the known one. A test replaces it.</summary>
        internal Func<string, bool>? AskAboutUnknownFile { get; set; }

        private bool AcceptUnknownFile(string archive)
        {
            if (_closed) return false;
            if (AskAboutUnknownFile != null) return AskAboutUnknownFile(archive);
            return MessageBoxLite.ShowConfirmOverride(
                $"\"{Path.GetFileName(archive)}\" is not the SynfulOrchestra {SynfulOrchestraInstaller.Version} file "
                + "that Zylafaun knows from Synful's website. It may be another version, or it may have been changed.\n\n"
                + "Start its setup only if you downloaded it from synful.com yourself.",
                "Unknown file", this, "Start Setup", "Cancel");
        }

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            _wait?.Cancel();
            base.OnClosed(e);
        }

        /// <summary>The "?" of the window's upper edge opens this window's help page.</summary>
        protected override void OnHelpRequested() => Help.HelpService.Show("install-synfulorchestra", this);
    }
}
