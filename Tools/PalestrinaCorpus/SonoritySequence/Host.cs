using System.Runtime.Loader;

namespace SonoritySequence;

/// <summary>Resolves Zylafaun's own dependencies out of the app's build folder, so this
/// console tool can call the shipped harmonic analyzer without copying the whole bin.
/// Same construction as TensionAnalysis's ZylafaunHost.</summary>
public static class ZylafaunHost
{
    /// <summary>The containing worktree's build folder, computed here without touching any
    /// type from the Zylafaun assembly: since C91 moved CorpusPaths into that assembly,
    /// asking it for the path from inside the resolver would recurse into the very
    /// resolution being attempted (this overflowed the stack on 2026-09-06). Same walk as
    /// CorpusPaths.FindRepoRoot: the nearest ancestor holding Zylafaun.csproj.</summary>
    public static string BinDir { get; } = FindBinDir();

    static string FindBinDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
            dir = dir.Parent;
        if (dir is null)
            throw new DirectoryNotFoundException(
                $"No Zylafaun.csproj found at or above '{AppContext.BaseDirectory}'.");
        return Path.Combine(dir.FullName, "bin", "Debug", "net10.0-windows");
    }

    public static void Install()
    {
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            string candidate = Path.Combine(BinDir, name.Name + ".dll");
            return File.Exists(candidate) ? ctx.LoadFromAssemblyPath(candidate) : null;
        };
    }
}
