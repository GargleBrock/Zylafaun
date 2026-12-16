using System;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Ambient, thread-scoped marker that suppresses capture of a word's
/// "realized" schematic while a DRAFT (non-committed) generation pass runs.
///
/// <para>ISS-066: the eager draft rebuild
/// (<c>DiatonicModalMonophonyStudioWindow.RunMelodyPipeline(draftOnly)</c> →
/// <c>GenerateMelodies</c>) re-projects every word and overwrites
/// <see cref="Zylafaun.ViewModels.ChantStudio.WordNode.LastSchematic"/> with a
/// fresh projection that is NEVER pushed to the piano-roll surface. Reading the
/// Word Editor from that mutable cache made the editor diverge from what plays
/// ("gets worse as I use it"). The fix decouples the two: the editor reads
/// <see cref="Zylafaun.ViewModels.ChantStudio.WordNode.RealizedSchematic"/> —
/// the schematic the surface was ACTUALLY emitted from — and that field is
/// captured by the <c>LastSchematic</c> setter only when NO draft scope is
/// active. Entering this scope around the draft generation therefore keeps the
/// realized artifact frozen to the last real emission/load while the draft is
/// free to mutate <c>LastSchematic</c>.</para>
///
/// <para>Reentrant (nesting-safe) and thread-scoped: the draft pass runs
/// synchronously on the UI dispatcher thread, so a per-thread counter is
/// sufficient and avoids leaking the suppression onto unrelated threads.</para>
/// </summary>
public static class ChantDraftScope
{
    [ThreadStatic] private static int _depth;

    /// <summary>True while a draft (non-committed) generation pass is running on this thread.</summary>
    public static bool IsActive => _depth > 0;

    /// <summary>Enters a draft scope; dispose to exit. Nestable.</summary>
    public static IDisposable Enter() => new Scope();

    private sealed class Scope : IDisposable
    {
        private bool _disposed;

        public Scope() => _depth++;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _depth--;
        }
    }
}
