using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

/// <summary>Locates the worktree, the corpus and the results folder from where the tool is
/// running, so both analyzers work in any worktree without an absolute path in the source.
/// Shared by source with TensionAnalysis.</summary>
public static class CorpusPaths
{
    public const string CorpusEnvVar = "ZYLAFAUN_PALESTRINA_CORPUS";

    /// <summary>The worktree root: the nearest directory at or above this tool's build folder
    /// that holds Zylafaun.csproj.</summary>
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string ToolRoot => Path.Combine(RepoRoot, "Tools", "PalestrinaCorpus");
    public static string ResultsDir => Path.Combine(ToolRoot, "Results");
    public static string CorpusFolder => Path.Combine(ToolRoot, "Corpus");
    /// <summary>The Corpus folder itself, not one source's subfolder: a corpus may be several
    /// sources side by side, and every registered reader looks under this root. Naming one
    /// subfolder here would silently measure one source and call it the corpus.</summary>
    public static string DefaultCorpusRoot => CorpusFolder;

    /// <summary>The containing worktree's own build folder — never another worktree's.</summary>
    public static string ZylafaunBin => Path.Combine(RepoRoot, "bin", "Debug", "net10.0-windows");

    public static string ReportScript => Path.Combine(ToolRoot, "Report", "build-report-pdf.ps1");

    /// <summary>Say that the committed PDF no longer matches what was just written. The PDF
    /// is built from the .md files in Results, so any analyzer run leaves it stale, and
    /// nothing rebuilds it automatically. Called by both tools after they write output.</summary>
    public static void PrintReportReminder()
    {
        Console.WriteLine();
        Console.WriteLine("The PDF report in Results is now out of date. Regenerate it with:");
        Console.WriteLine($"  {ReportScript}");
    }

    /// <summary>Names the worktree where the tool's own build folder is not inside it: a build
    /// made beside the tree (dotnet's --artifacts-path) while the program built in place is in
    /// use. The folder must hold Zylafaun.csproj.</summary>
    public const string RepoRootEnvVar = "ZYLAFAUN_REPO_ROOT";

    static string FindRepoRoot()
    {
        if (Environment.GetEnvironmentVariable(RepoRootEnvVar) is { Length: > 0 } named
            && File.Exists(Path.Combine(named, "Zylafaun.csproj")))
            return Path.GetFullPath(named);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
            dir = dir.Parent;
        if (dir is null)
            throw new DirectoryNotFoundException(
                $"No Zylafaun.csproj found at or above '{AppContext.BaseDirectory}'. These tools " +
                "expect to live at Tools\\PalestrinaCorpus inside a Zylafaun worktree.");
        return dir.FullName;
    }

    /// <summary>Corpus location, in order of precedence: the first command-line argument, then
    /// the ZYLAFAUN_PALESTRINA_CORPUS environment variable, then the folder the downloader
    /// writes into. A folder counts as a corpus if it holds files any registered reader can
    /// read, so this does not know what formats exist — see CorpusSources.cs. The encodings
    /// are deliberately not in the repository — see Tools\PalestrinaCorpus\README.md.</summary>
    public static string ResolveCorpusRoot(string[] args)
    {
        string root = args.Length > 0 && !args[0].StartsWith('-') ? args[0]
                    : Environment.GetEnvironmentVariable(CorpusEnvVar) is { Length: > 0 } env ? env
                    : DefaultCorpusRoot;

        if (!CorpusRegistry.AnyCorpusFilesUnder(root))
        {
            string patterns = string.Join(", ", CorpusRegistry.Patterns);
            string downloader = Path.Combine(CorpusFolder, "download_palestrina_curated.ps1");
            throw new DirectoryNotFoundException(
                $"No readable corpus files ({patterns}) found under '{root}'.\n\n" +
                "The Palestrina corpus is not distributed with this project. To obtain the\n" +
                "curated MIDI set:\n" +
                $"  powershell -ExecutionPolicy Bypass -File \"{downloader}\"\n\n" +
                $"Or point this tool at an existing copy: pass the folder as the first argument, or set {CorpusEnvVar}.\n" +
                $"See {Path.Combine(ToolRoot, "README.md")} for provenance and licensing.");
        }

        return root;
    }
}
