using System;
using System.IO;

namespace Zylafaun.Services.Infrastructure
{
    /// <summary>
    /// Names the working folder and the git branch this binary was built from, so
    /// a running window can say which of the parallel worktrees it came from.
    /// Every worktree's executable is named Zylafaun and every window carried the
    /// identical title "Zylafaun", which left the taskbar buttons
    /// indistinguishable whenever several were open at once.
    /// </summary>
    internal static class BuildIdentity
    {
        /// <summary>Product name, shown at the end of every window title.</summary>
        private const string ProductName = "Zylafaun";

        /// <summary>
        /// Written next to the executable by the StampBuildBranch target in
        /// Zylafaun.csproj. Absent or empty when git could not be run at build time.
        /// </summary>
        private const string BranchStampFileName = "build-branch.txt";

        private static readonly Lazy<string> _treeName = new(ReadTreeName);
        private static readonly Lazy<string> _branchName = new(ReadBranchName);

        /// <summary>
        /// Short name of the worktree folder this binary was built in: "sketch"
        /// for E:\ZylaphonX\Zylafaun-sketch, "trunk" for E:\ZylaphonX\Zylafaun.
        /// </summary>
        internal static string TreeName => _treeName.Value;

        /// <summary>
        /// The git branch that was checked out when this binary was compiled, or
        /// an empty string when the build could not determine it.
        /// </summary>
        internal static string BranchName => _branchName.Value;

        /// <summary>
        /// The window title. The distinguishing part comes first because taskbar
        /// buttons truncate from the right; a leading "Zylafaun" would leave every
        /// button reading the same thing, which is the defect this repairs.
        /// The distinguishing part is the branch name alone, exactly as git names
        /// it (his ruling 2026-08-24): the old form led with the folder name,
        /// which differs from the branch name for several threads ("serial" vs
        /// wip/row-studio) and so put two different names for one thread in a
        /// single title. The folder name appears only as the fallback when the
        /// branch stamp is missing.
        /// </summary>
        internal static string WindowTitle =>
            BranchName.Length == 0
                ? $"{TreeName} — {ProductName}"
                : $"{BranchName} — {ProductName}";

        /// <summary>
        /// The title with a composition open: the branch title above, then the
        /// composition's name (his report 2026-11-05: with several copies open, a loaded
        /// composition took the branch name out of the title, "so I'm not sure which
        /// window is which"). Every place that names the open composition in the title
        /// goes through here.
        /// </summary>
        internal static string WindowTitleFor(string? documentTitle) =>
            string.IsNullOrWhiteSpace(documentTitle) ? WindowTitle : $"{WindowTitle} — {documentTitle}";

        private static string ReadTreeName()
        {
            try
            {
                // The executable sits at <worktree>\bin\Debug\net10.0-windows, so
                // the worktree folder is three levels above the base directory.
                var directory = new DirectoryInfo(AppContext.BaseDirectory);
                for (int level = 0; level < 3 && directory?.Parent is not null; level++)
                {
                    directory = directory.Parent;
                }

                var folder = directory?.Name ?? string.Empty;
                if (folder.Length == 0)
                {
                    return "unknown";
                }

                // A thread folder names its thread in the suffix after the hyphen.
                // The bare trunk folder "Zylafaun" carries no thread.
                if (folder.Equals(ProductName, StringComparison.OrdinalIgnoreCase))
                {
                    return "trunk";
                }

                return folder.StartsWith(ProductName + "-", StringComparison.OrdinalIgnoreCase)
                    ? folder.Substring(ProductName.Length + 1)
                    : folder;
            }
            catch
            {
                return "unknown";
            }
        }

        private static string ReadBranchName()
        {
            try
            {
                var stampPath = Path.Combine(AppContext.BaseDirectory, BranchStampFileName);
                return File.Exists(stampPath) ? File.ReadAllText(stampPath).Trim() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
