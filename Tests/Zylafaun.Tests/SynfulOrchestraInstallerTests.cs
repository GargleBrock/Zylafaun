using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using Xunit;
using Zylafaun.Services.Playback;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// Tools ▸ SynfulOrchestra ▸ Install SynfulOrchestra (ruling D609). No test opens a web browser
/// or starts a real setup: both are replaced, and the folders are the test's own.
/// </summary>
public sealed class SynfulOrchestraInstallerTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "ZylafaunTests", $"Synful-{Guid.NewGuid():N}")).FullName;

    private readonly List<string> _opened = new();
    private readonly List<string> _started = new();
    private readonly List<SynfulInstallStep> _steps = new();

    private string Downloads => Directory.CreateDirectory(Path.Combine(_root, "Downloads")).FullName;
    private string Vst3 => Path.Combine(_root, "VST3");

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    // ── where the file comes from ───────────────────────────────────────────────

    [Fact]
    public async Task The_known_file_already_in_Downloads_is_used_and_no_browser_opens()
    {
        string archive = Archive(Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName));
        var result = await Install(Installer(known: archive));

        Assert.Equal(SynfulInstallResult.Installed, result);
        Assert.Empty(_opened);
        Assert.Equal("SynfulOrchestraSetup.exe", Path.GetFileName(Assert.Single(_started)));
    }

    [Fact]
    public async Task Otherwise_the_browser_is_opened_and_the_file_is_used_once_it_is_complete()
    {
        string finished = Archive(Path.Combine(_root, "finished.zip"));
        byte[] whole = File.ReadAllBytes(finished);
        string arriving = Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName);

        // Half the file is there at first; the rest comes later.
        var installer = Installer(known: finished, openInBrowser: _ => File.WriteAllBytes(arriving, whole[..(whole.Length / 2)]));
        var installing = Install(installer);
        await Task.Delay(200);
        Assert.Equal(SynfulInstallStep.WaitingForDownload, _steps.Last());
        Assert.Empty(_started);

        File.WriteAllBytes(arriving, whole);
        Assert.Equal(SynfulInstallResult.Installed, await installing);
        Assert.Equal(SynfulOrchestraInstaller.DownloadAddress, Assert.Single(_opened));
    }

    /// <summary>A file of that name which is not the known one, there before Install was
    /// pressed, is passed over: the download is made.</summary>
    [Fact]
    public async Task An_unknown_file_already_in_Downloads_is_passed_over()
    {
        string finished = Archive(Path.Combine(_root, "finished.zip"));
        string old = Archive(Path.Combine(Downloads, "SynfulOrchestraSetup-260.zip"), content: "older");
        var installer = Installer(known: finished,
            openInBrowser: _ => File.Copy(finished, Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName)));

        Assert.Equal(SynfulInstallResult.Installed, await Install(installer, accept: _ => throw new Xunit.Sdk.XunitException("asked")));
        Assert.Single(_opened);
        Assert.True(File.Exists(old));
    }

    [Fact]
    public async Task The_wait_for_the_download_can_be_ended()
    {
        using var stop = new CancellationTokenSource();
        var installing = Install(Installer(known: null), stop: stop.Token);
        await Task.Delay(100);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => installing);
        Assert.Empty(_started);
    }

    [Fact]
    public void The_download_address_is_on_Synfuls_website_and_secure()
    {
        var address = new Uri(SynfulOrchestraInstaller.DownloadAddress);
        Assert.Equal("https", address.Scheme);
        Assert.Equal("www.synful.com", address.Host);
        Assert.EndsWith(SynfulOrchestraInstaller.ArchiveName, address.Query);
    }

    // ── what is started ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_setup_of_an_unknown_file_starts_only_when_it_is_accepted(bool accepted)
    {
        string chosen = Archive(Path.Combine(_root, "SynfulOrchestraSetup-280.zip"));
        var asked = new List<string>();
        var result = await Install(Installer(known: null), chosen, file => { asked.Add(file); return accepted; });

        Assert.Equal(chosen, Assert.Single(asked));
        Assert.Equal(accepted ? 1 : 0, _started.Count);
        Assert.Equal(accepted ? SynfulInstallResult.Installed : SynfulInstallResult.FileNotAccepted, result);
    }

    [Fact]
    public async Task A_file_without_Synfuls_setup_starts_nothing()
    {
        string other = Archive(Path.Combine(_root, "other.zip"), entry: "Something.exe");
        string text = Path.Combine(_root, "text.zip");
        File.WriteAllText(text, "not a zip file");

        Assert.Equal(SynfulInstallResult.NoSetupInFile, await Install(Installer(known: null), other));
        Assert.Equal(SynfulInstallResult.NoSetupInFile, await Install(Installer(known: null), text));
        Assert.Empty(_started);
    }

    [Fact]
    public async Task The_setup_keeps_the_mark_of_a_file_from_the_internet_and_is_removed_afterwards()
    {
        string archive = Archive(Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName));
        const string Mark = "[ZoneTransfer]\r\nZoneId=3\r\n";
        File.WriteAllText(archive + ":Zone.Identifier", Mark);

        string? onSetup = null;
        await Install(Installer(known: archive, runSetup: setup =>
        {
            onSetup = File.ReadAllText(setup + ":Zone.Identifier");
            return Task.FromResult(0);
        }));

        Assert.Equal(Mark, onSetup);
        Assert.False(Directory.Exists(Path.GetDirectoryName(_started.Single())));
        Assert.True(File.Exists(archive)); // his download stays
    }

    // ── how it ended ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, true, SynfulInstallResult.Installed)]
    [InlineData(0, false, SynfulInstallResult.PluginNotFound)]
    [InlineData(2, false, SynfulInstallResult.SetupCancelled)]
    [InlineData(5, false, SynfulInstallResult.SetupCancelled)]
    [InlineData(1, false, SynfulInstallResult.SetupFailed)]
    public async Task The_result_follows_the_setups_exit_code_and_the_plugin_found(int code, bool plugin, SynfulInstallResult expected)
    {
        string archive = Archive(Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName));
        var installer = Installer(known: archive, plugin: plugin, runSetup: _ => Task.FromResult(code));
        Assert.Equal(expected, await Install(installer));
        Assert.Equal(code, installer.SetupExitCode);
    }

    /// <summary>Windows' own question before an unsigned setup, answered with "Don't run".</summary>
    [Fact]
    public async Task A_setup_the_user_does_not_let_Windows_start_counts_as_cancelled()
    {
        string archive = Archive(Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName));
        var installer = Installer(known: archive, runSetup: _ => throw new Win32Exception(1223));
        Assert.Equal(SynfulInstallResult.SetupCancelled, await Install(installer));
    }

    [Fact]
    public void The_plugin_is_found_in_the_VST3_folder_and_in_its_makers_folder_there()
    {
        var installer = Installer(known: null, plugin: false);
        Assert.Null(installer.FindPlugin()); // no VST3 folder at all

        Directory.CreateDirectory(Path.Combine(Vst3, "Kontakt 8.vst3"));
        Assert.Null(installer.FindPlugin());

        string inMakersFolder = Path.Combine(Directory.CreateDirectory(Path.Combine(Vst3, "Synful")).FullName, "SynfulOrchestra.vst3");
        File.WriteAllText(inMakersFolder, "");
        Assert.Equal(inMakersFolder, installer.FindPlugin());
    }

    /// <summary>The checksum in the code against the real download, and the parts the other
    /// tests replace: the Downloads folder and the start of a program, here one of Windows' own
    /// in place of the setup. Does nothing unless SYNFUL_ARCHIVE names the download.</summary>
    [Fact]
    public async Task The_real_download_is_the_known_file()
    {
        string? archive = Environment.GetEnvironmentVariable("SYNFUL_ARCHIVE");
        if (string.IsNullOrEmpty(archive)) return;
        string folder = Path.GetDirectoryName(archive)!;
        var installer = new SynfulOrchestraInstaller { DownloadsFolder = folder };
        Assert.True(installer.IsKnown(archive));
        Assert.Equal(Path.GetFullPath(archive), Path.GetFullPath(Assert.Single(installer.FinishedDownloads())));

        var asShipped = new SynfulOrchestraInstaller();
        Assert.True(Directory.Exists(asShipped.DownloadsFolder), asShipped.DownloadsFolder);
        Assert.EndsWith(@"\Common Files\VST3", asShipped.Vst3Folder);
        Assert.Equal(0, await asShipped.RunSetup(Path.Combine(Environment.SystemDirectory, "hostname.exe")));
        Assert.NotEqual(0, await asShipped.RunSetup(Path.Combine(Environment.SystemDirectory, "where.exe")));
    }

    // ── the menu and the window ─────────────────────────────────────────────────

    [Fact]
    public void The_Tools_menu_holds_the_SynfulOrchestra_submenu_with_its_one_item()
    {
        var window = XDocument.Load(Path.Combine(RepoRoot(), "Views", "MainWindow.xaml"));
        XElement Item(XContainer within, string header) => within.Descendants()
            .Single(e => e.Name.LocalName == "MenuItem" && ((string?)e.Attribute("Header"))?.Replace("_", "") == header);

        var submenu = Item(Item(window, "Tools"), "SynfulOrchestra");
        var only = Assert.Single(submenu.Elements(), e => e.Name.LocalName == "MenuItem");
        Assert.Equal("Install SynfulOrchestra", ((string?)only.Attribute("Header"))!.Replace("_", ""));
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "Help", "Content", "install-synfulorchestra.md")));
    }

    /// <summary>The window through one installation. SYNFUL_DIALOG_PICTURES names a folder for
    /// pictures of it before, during and after.</summary>
    [Fact]
    public void The_window_says_how_the_installation_stands()
    {
        string finished = Archive(Path.Combine(_root, "finished.zip"));
        var arrive = new TaskCompletionSource<int>();
        TestApplication.RunOnApplicationThread(() =>
        {
            var installer = Installer(known: finished, plugin: false, runSetup: _ => arrive.Task);
            var dialog = new InstallSynfulOrchestraDialog(installer)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000, Top = -32000,
                ShowActivated = false,
            };
            dialog.Show();
            try
            {
                var status = (TextBlock)dialog.FindName("StatusText");
                var install = (Button)dialog.FindName("InstallButton");
                var choose = (Button)dialog.FindName("ChooseFileButton");
                PumpUntil(() => dialog.Opacity >= 1);
                Assert.Equal("Not installed", status.Text);
                Draw(dialog, "1-not-installed");

                install.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(() => _opened.Count == 1 && status.Text.StartsWith("Waiting", StringComparison.Ordinal));
                Assert.False(install.IsEnabled);
                Assert.True(choose.IsEnabled);
                Draw(dialog, "2-waiting");

                File.Copy(finished, Path.Combine(Downloads, SynfulOrchestraInstaller.ArchiveName));
                PumpUntil(() => status.Text == "Synful's setup is running");
                Assert.False(choose.IsEnabled);

                Directory.CreateDirectory(Path.Combine(Vst3, "SynfulOrchestra.vst3"));
                arrive.SetResult(0);
                PumpUntil(() => dialog.Installation.IsCompleted);
                Assert.Equal("Installed", status.Text);
                Assert.True(install.IsEnabled);
                Draw(dialog, "3-installed");
            }
            finally { dialog.Close(); }
        });
    }

    // ── helpers ─────────────────────────────────────────────────────────────────

    private SynfulOrchestraInstaller Installer(string? known, bool plugin = true,
        Action<string>? openInBrowser = null, Func<string, Task<int>>? runSetup = null)
    {
        if (plugin) Directory.CreateDirectory(Path.Combine(Vst3, "SynfulOrchestra.vst3"));
        return new SynfulOrchestraInstaller
        {
            KnownArchiveSha256 = known == null ? "" : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(known))),
            DownloadsFolder = Downloads,
            Vst3Folder = Vst3,
            CheckInterval = TimeSpan.FromMilliseconds(20),
            OpenInBrowser = address => { _opened.Add(address); openInBrowser?.Invoke(address); },
            RunSetup = setup =>
            {
                Assert.True(File.Exists(setup));
                _started.Add(setup);
                return runSetup?.Invoke(setup) ?? Task.FromResult(0);
            },
        };
    }

    private Task<SynfulInstallResult> Install(SynfulOrchestraInstaller installer, string? chosen = null,
        Func<string, bool>? accept = null, CancellationToken stop = default)
        => installer.InstallAsync(chosen, accept ?? (_ => true), _steps.Add, stop);

    private static string Archive(string path, string entry = "SynfulOrchestraSetup.exe", string content = "setup")
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
        writer.Write(content);
        return path;
    }

    private static void PumpUntil(Func<bool> done)
    {
        var limit = DateTime.UtcNow.AddSeconds(20);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < limit, "the window did not come to the expected state in 20 seconds");
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
    }

    private static void Draw(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("SYNFUL_DIALOG_PICTURES");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        window.UpdateLayout();
        const double Scale = 2;
        var content = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
            context.DrawRectangle(new VisualBrush(content), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
        var picture = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth * Scale),
            (int)Math.Ceiling(content.ActualHeight * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        picture.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "Zylafaun.csproj"))) folder = folder.Parent;
        return folder!.FullName;
    }
}
