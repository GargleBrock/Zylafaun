using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Playback
{
    /// <summary>What an installation of SynfulOrchestra is doing now.</summary>
    public enum SynfulInstallStep
    {
        CheckingFile,
        WaitingForDownload,
        SetupRunning,
    }

    /// <summary>How an installation of SynfulOrchestra ended.</summary>
    public enum SynfulInstallResult
    {
        /// <summary>Synful's setup ended and its VST3 plug-in is on this computer.</summary>
        Installed,

        /// <summary>The setup, or Windows' question before it, was cancelled.</summary>
        SetupCancelled,

        /// <summary>The setup ended with an error; <see cref="SynfulOrchestraInstaller.SetupExitCode"/> holds its code.</summary>
        SetupFailed,

        /// <summary>The setup ended without an error, and no VST3 plug-in of Synful's was found.</summary>
        PluginNotFound,

        /// <summary>The file holds no setup program of SynfulOrchestra.</summary>
        NoSetupInFile,

        /// <summary>The file is not the one known from Synful's website, and it was not accepted.</summary>
        FileNotAccepted,
    }

    /// <summary>
    /// Installs SynfulOrchestra, the orchestra plug-in Synful gives away on its own website
    /// (ruling D609). Nothing of Synful's is part of Zylafaun: the user's web browser downloads
    /// the file, and Synful's own setup installs it.
    ///
    /// <para>The program makes no network connection (D602), so the download address is handed to
    /// Windows, which opens it in the web browser, and the finished file is looked for in the
    /// Downloads folder.</para>
    ///
    /// <para>Synful's setup carries no digital signature. The file is therefore compared with the
    /// one that stood on Synful's website on 2026-12-30, and any other is started only when the
    /// caller accepts it.</para>
    /// </summary>
    public sealed class SynfulOrchestraInstaller
    {
        public const string Version = "2.7.1";

        /// <summary>The Windows download linked from https://www.synful.com/download.</summary>
        public const string DownloadAddress =
            "https://www.synful.com/_files/archives/fcb387_3500a2198b7a4d5ba70c4d44267dd91a.zip?dn=SynfulOrchestraSetup-271.zip";

        /// <summary>The name the web browser saves the download under.</summary>
        public const string ArchiveName = "SynfulOrchestraSetup-271.zip";

        // A second download of the same file is saved as "SynfulOrchestraSetup-271 (1).zip".
        private const string ArchivePattern = "SynfulOrchestraSetup*.zip";
        private const string SetupName = "SynfulOrchestraSetup.exe";

        // Windows' error for a program the user chose not to start.
        private const int CancelledByUser = 1223;

        // The exit codes of Inno Setup, which Synful's setup is made with.
        private const int SetupDone = 0;
        private const int SetupCancelledBeforeInstalling = 2;
        private const int SetupCancelledWhileInstalling = 5;
        private const int SetupDoneAfterRestart = 8;

        /// <summary>SHA-256 of the archive on Synful's website on 2026-12-30. A test gives its own.</summary>
        internal string KnownArchiveSha256 { get; init; } =
            "DEE10884B8592454A1B4096C2739BFDAC1B0BA765F10832B503B59D8DC18A65D";

        internal string DownloadsFolder { get; init; } = FindDownloadsFolder();

        /// <summary>Where Windows keeps VST3 plug-ins for every program.</summary>
        internal string Vst3Folder { get; init; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "VST3");

        internal TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(1);

        internal Action<string> OpenInBrowser { get; init; } = address =>
            Process.Start(new ProcessStartInfo { FileName = address, UseShellExecute = true })?.Dispose();

        /// <summary>Starts the setup program named and returns its exit code when it has ended.</summary>
        internal Func<string, Task<int>> RunSetup { get; init; } = RunSetupProgram;

        /// <summary>The exit code of the last setup that ended.</summary>
        public int SetupExitCode { get; private set; }

        /// <summary>The full name of Synful's VST3 plug-in on this computer, or null when there is none.</summary>
        public string? FindPlugin()
        {
            try
            {
                if (!Directory.Exists(Vst3Folder)) return null;
                // A VST3 plug-in is a file or a folder of that ending, here or in its maker's own folder.
                return new[] { Vst3Folder }
                    .Concat(Directory.EnumerateDirectories(Vst3Folder)
                        .Where(folder => !folder.EndsWith(".vst3", StringComparison.OrdinalIgnoreCase)))
                    .SelectMany(EntriesOrNone)
                    .FirstOrDefault(entry => Path.GetFileName(entry).Contains("Synful", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TraceLogger.LogInspectorEvent("SynfulOrchestra", $"the VST3 folder could not be read: {ex.Message}");
                return null;
            }

            static IEnumerable<string> EntriesOrNone(string folder)
            {
                try { return Directory.GetFileSystemEntries(folder, "*.vst3"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
            }
        }

        /// <summary>
        /// Installs SynfulOrchestra from <paramref name="chosenArchive"/>, or, when that is null,
        /// from the file in the Downloads folder, downloaded first when it is not there yet.
        /// </summary>
        /// <param name="acceptUnknownFile">Asked, with the file's full name, before a setup is
        /// started from a file other than the known one.</param>
        /// <param name="onStep">Told what the installation is doing.</param>
        /// <param name="stopWaiting">Ends the wait for the download with an
        /// <see cref="OperationCanceledException"/>. A setup already started is not stopped.</param>
        public async Task<SynfulInstallResult> InstallAsync(string? chosenArchive,
            Func<string, bool> acceptUnknownFile, Action<SynfulInstallStep> onStep, CancellationToken stopWaiting)
        {
            onStep(SynfulInstallStep.CheckingFile);
            string archive = chosenArchive ?? await FindOrDownloadAsync(onStep, stopWaiting);

            string workFolder = Path.Combine(Path.GetTempPath(), $"Zylafaun-SynfulOrchestra-{Guid.NewGuid():N}");
            try
            {
                string setup;
                // Held open from the comparison to the unpacking, so the file cannot change in between.
                using (var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    bool known = await Task.Run(() => IsKnown(file));
                    stopWaiting.ThrowIfCancellationRequested();

                    using var zip = OpenZip(file);
                    if (zip == null || SetupIn(zip) is not { } entry) return SynfulInstallResult.NoSetupInFile;
                    if (!known && !acceptUnknownFile(archive)) return SynfulInstallResult.FileNotAccepted;

                    Directory.CreateDirectory(workFolder);
                    setup = Path.Combine(workFolder, SetupName);
                    await Task.Run(() => entry.ExtractToFile(setup));
                    stopWaiting.ThrowIfCancellationRequested();
                }
                CopyInternetMark(archive, setup);

                TraceLogger.LogInspectorEvent("SynfulOrchestra", $"starting Synful's setup from {archive}");
                onStep(SynfulInstallStep.SetupRunning);
                try { SetupExitCode = await RunSetup(setup); }
                catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
                {
                    return SynfulInstallResult.SetupCancelled;
                }

                TraceLogger.LogInspectorEvent("SynfulOrchestra", $"Synful's setup ended with code {SetupExitCode}");
                return SetupExitCode switch
                {
                    SetupCancelledBeforeInstalling or SetupCancelledWhileInstalling => SynfulInstallResult.SetupCancelled,
                    SetupDone or SetupDoneAfterRestart => FindPlugin() != null
                        ? SynfulInstallResult.Installed
                        : SynfulInstallResult.PluginNotFound,
                    _ => SynfulInstallResult.SetupFailed,
                };
            }
            finally
            {
                try { if (Directory.Exists(workFolder)) Directory.Delete(workFolder, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    TraceLogger.LogInspectorEvent("SynfulOrchestra", $"{workFolder} could not be removed: {ex.Message}");
                }
            }
        }

        /// <summary>The known file in the Downloads folder, or else the first file the web
        /// browser finishes there after the download address was opened.</summary>
        private async Task<string> FindOrDownloadAsync(Action<SynfulInstallStep> onStep, CancellationToken stopWaiting)
        {
            var here = new HashSet<string>();
            foreach (string archive in await Task.Run(FinishedDownloads, stopWaiting))
            {
                if (await Task.Run(() => IsKnown(archive), stopWaiting)) return archive;
                here.Add(Stamp(archive));
            }

            TraceLogger.LogInspectorEvent("SynfulOrchestra", $"opening {DownloadAddress} in the web browser");
            OpenInBrowser(DownloadAddress);
            onStep(SynfulInstallStep.WaitingForDownload);
            while (true)
            {
                await Task.Delay(CheckInterval, stopWaiting);
                var arrived = (await Task.Run(FinishedDownloads, stopWaiting)).FirstOrDefault(a => !here.Contains(Stamp(a)));
                if (arrived == null) continue;
                onStep(SynfulInstallStep.CheckingFile);
                return arrived;
            }
        }

        private static string Stamp(string file) => $"{file}|{File.GetLastWriteTimeUtc(file).Ticks}";

        /// <summary>Synful's archives in the Downloads folder that are complete, the newest first.
        /// A file still being written cannot be opened, or lacks the list of contents that stands
        /// at the end of a zip file.</summary>
        internal IReadOnlyList<string> FinishedDownloads()
        {
            if (!Directory.Exists(DownloadsFolder)) return Array.Empty<string>();
            return Directory.GetFiles(DownloadsFolder, ArchivePattern)
                .Where(HoldsSetup)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToList();
        }

        private static bool HoldsSetup(string archive)
        {
            try
            {
                using var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var zip = OpenZip(file);
                return zip != null && SetupIn(zip) != null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }

        private static ZipArchive? OpenZip(Stream file)
        {
            try { return new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true); }
            catch (InvalidDataException) { return null; }
        }

        private static ZipArchiveEntry? SetupIn(ZipArchive zip)
        {
            try
            {
                return zip.Entries.FirstOrDefault(entry =>
                    entry.Name.StartsWith("SynfulOrchestra", StringComparison.OrdinalIgnoreCase)
                    && entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            }
            catch (InvalidDataException) { return null; }
        }

        internal bool IsKnown(string archive)
        {
            try
            {
                using var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read);
                return IsKnown(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }

        private bool IsKnown(Stream file)
        {
            string found = Convert.ToHexString(SHA256.HashData(file));
            file.Position = 0;
            return string.Equals(found, KnownArchiveSha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gives the unpacked setup the mark the web browser put on the download, by which Windows
        /// knows a file from the internet and checks it before it runs. Windows' own unpacking
        /// does the same; without it that check would be passed over.
        /// </summary>
        private static void CopyInternetMark(string archive, string setup)
        {
            const string Mark = ":Zone.Identifier";
            string mark;
            try { mark = File.ReadAllText(archive + Mark); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return; // the download carries none
            }
            File.WriteAllText(setup + Mark, mark);
        }

        private static async Task<int> RunSetupProgram(string setup)
        {
            // Not on the caller's thread: the call returns only once Windows' own question
            // before an unsigned program is answered, and the program would stand still until then.
            using var process = await Task.Run(() => Process.Start(new ProcessStartInfo
            {
                FileName = setup,
                WorkingDirectory = Path.GetDirectoryName(setup)!,
                UseShellExecute = true,
            })) ?? throw new InvalidOperationException("Windows did not start Synful's setup.");
            await process.WaitForExitAsync();
            return process.ExitCode;
        }

        /// <summary>The Downloads folder, wherever the user has it.</summary>
        private static string FindDownloadsFolder()
        {
            var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(in downloads, 0, IntPtr.Zero, out IntPtr path) == 0)
            {
                try { return Marshal.PtrToStringUni(path)!; }
                finally { Marshal.FreeCoTaskMem(path); }
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, IntPtr token, out IntPtr path);
    }
}
