using System.Reflection;
using System.Runtime.Loader;

namespace TensionAnalysis;

/// <summary>Resolves Zylafaun's own dependencies out of the app's build folder, so this
/// console tool can call the shipped harmonic analyzer without copying the whole bin.</summary>
public static class ZylafaunHost
{
    public static string BinDir => PalestrinaAnalysis.CorpusPaths.ZylafaunBin;

    public static void Install()
    {
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            string candidate = Path.Combine(BinDir, name.Name + ".dll");
            return File.Exists(candidate) ? ctx.LoadFromAssemblyPath(candidate) : null;
        };
    }
}
