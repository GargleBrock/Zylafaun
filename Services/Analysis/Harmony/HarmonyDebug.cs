// Ported from LLM_Music_Tests (an earlier project of this author's) — a hand-written harmonic
// analyzer. Port notes: the original used System.Diagnostics.Debug.Assert/Fail, which in
// modern .NET can terminate the process on failure when no debugger is attached. This shim
// preserves the original *Release* semantics (check, continue) while surfacing failures in
// the Inspector log per project convention (never a MessageBox).
#nullable disable
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Analysis.Harmony
{
    internal static class HarmonyDebug
    {
        public static void Assert(bool condition, string message = "")
        {
            if (!condition)
            {
                TraceLogger.LogInspectorEvent("HarmonyAssert", message.Length == 0 ? "assertion failed" : message);
            }
        }

        public static void Fail(string message)
        {
            TraceLogger.LogInspectorEvent("HarmonyFail", message);
        }
    }

    /// <summary>
    /// Thrown for invalid analyzer input (missing/unsupported key, too few notes,
    /// enharmonic duplicates). Replaces the original project's MessageBox validation.
    /// </summary>
    public class HarmonicAnalysisException : Exception
    {
        public HarmonicAnalysisException(string message) : base(message) { }
    }
}
