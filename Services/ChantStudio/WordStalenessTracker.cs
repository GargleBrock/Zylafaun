using System.Collections.Generic;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Process-wide registry of WordNode ids whose generated surface is currently
/// out of date with respect to the word's edited schematic.  Used by the hybrid
/// Word-Edit propagation layer (Phase 2 of selection sync) so the Navigator,
/// the piano roll, and the status bar can all surface a single source of truth
/// for "which words need regenerating".
///
/// <para>Lifecycle: in-memory only.  Reload regenerates surface from schematic,
/// so staleness has no meaning across sessions.</para>
///
/// <para>Concurrency: all mutations happen on the WPF UI thread; callers must
/// not call from background threads without marshalling.</para>
/// </summary>
public sealed class WordStalenessTracker
{
    private readonly HashSet<string> _stale = new(System.StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised whenever the set of stale word ids changes.</summary>
    public event System.EventHandler? StaleWordsChanged;

    /// <summary>Number of words currently flagged stale.</summary>
    public int Count => _stale.Count;

    /// <summary>True when any word is currently flagged stale.</summary>
    public bool HasStale => _stale.Count > 0;

    /// <summary>Snapshot of all stale word ids.</summary>
    public IReadOnlyCollection<string> StaleWordIds => _stale;

    /// <summary>True when the given word id is currently flagged stale.</summary>
    public bool IsStale(string? wordId)
        => !string.IsNullOrEmpty(wordId) && _stale.Contains(wordId);

    /// <summary>Marks a word stale.  No-op when the id is null/empty or already stale.</summary>
    public void MarkStale(string? wordId)
    {
        if (string.IsNullOrEmpty(wordId)) return;
        if (_stale.Add(wordId))
            StaleWordsChanged?.Invoke(this, System.EventArgs.Empty);
    }

    /// <summary>Clears the stale flag for a single word.  No-op when not currently stale.</summary>
    public void ClearStale(string? wordId)
    {
        if (string.IsNullOrEmpty(wordId)) return;
        if (_stale.Remove(wordId))
            StaleWordsChanged?.Invoke(this, System.EventArgs.Empty);
    }

    /// <summary>Clears every stale flag.  No-op when nothing is stale.</summary>
    public void ClearAll()
    {
        if (_stale.Count == 0) return;
        _stale.Clear();
        StaleWordsChanged?.Invoke(this, System.EventArgs.Empty);
    }
}
