using System.Collections.Generic;
using System.Linq;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Hybrid Word-Edit propagation service.  Maps a <see cref="WordNode"/> back to
/// the contiguous span of piano-roll surface events that were originally emitted
/// from its <see cref="WordNode.LastSchematic"/>, classifies whether that span
/// is still a faithful 1:1 reflection of the cached schematic ("clean"), and
/// — for the simple in-place case — replaces the pitches of the existing notes
/// without disturbing their timing or surrounding bar geometry.
///
/// <para>Design constraints (per copilot-instructions):
/// <list type="bullet">
///   <item>This service does NOT regenerate or write surface bars on its own;
///         a structural change must go back through the chant-studio
///         <c>RunMelodyPipeline</c>.</item>
///   <item>Provenance is always carried by <see cref="ProgenitorLink"/>; ids
///         and entry indices are the only join keys, never object identity.</item>
///   <item>The clean/dirty test is conservative: if anything looks ambiguous
///         (rests interleaved, manual edits, count mismatch, missing
///         schematic), the span is treated as dirty and the word is flagged
///         stale via <see cref="WordStalenessTracker"/> for explicit user
///         regeneration.</item>
/// </list></para>
/// </summary>
public sealed class WordSurfaceSyncService
{
    private readonly WordStalenessTracker _tracker;

    public WordSurfaceSyncService(WordStalenessTracker tracker)
    {
        _tracker = tracker ?? throw new System.ArgumentNullException(nameof(tracker));
    }

    /// <summary>
    /// Returns every surface note whose <see cref="ProgenitorLink.SourceWordId"/>
    /// matches the given word, ordered by <see cref="ProgenitorLink.EntryIndex"/>
    /// and then absolute start time.  Reprise leaves share their originator's
    /// id, so callers that only want the originator's emission must filter
    /// further (e.g. by absolute-start grouping).
    /// </summary>
    public static IReadOnlyList<ZyNote> LocateSpan(WordNode word, IEnumerable<ZyNote> sourceNotes)
    {
        if (word is null || sourceNotes is null)
            return System.Array.Empty<ZyNote>();

        string wordId = word.Id.ToString("N");
        return sourceNotes
            .Where(n => n.ProgenitorLink.HasValue
                && string.Equals(n.ProgenitorLink.Value.SourceWordId, wordId, System.StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.AbsoluteStartTime)
            .ThenBy(n => n.ProgenitorLink!.Value.EntryIndex)
            .ToList();
    }

    /// <summary>
    /// Returns the earliest <see cref="ZyNote.AbsoluteStartTime"/> among surface
    /// notes whose <see cref="ProgenitorLink.SourceWordId"/> is one of
    /// <paramref name="wordIds"/>, or null when none match.
    ///
    /// <para>This is the surface ground truth for "the first event of a structural
    /// node": pass the ids of every descendant word of the clicked node and the
    /// result is the chronon to seek the cursor to. It reads the realized surface
    /// directly, so it is independent of the navigator tree's offset ordering —
    /// a word that sorts later in the tree but whose surface note happens to start
    /// earlier still wins, and the cursor lands on the node's TRUE first event
    /// rather than on whichever single "head word" the tree order nominated.</para>
    ///
    /// <para>Ids join case-insensitively (provenance ids are <c>"N"</c>-format
    /// guids). Reprise leaves share their originator's id, so a node that is a
    /// reprise will resolve to the originator's earliest note; callers that must
    /// disambiguate a reprise use the reference/position path instead.</para>
    /// </summary>
    public static ulong? FirstEventTickForWordIds(
        IEnumerable<ZyNote> sourceNotes, IEnumerable<string> wordIds)
    {
        if (sourceNotes is null || wordIds is null)
            return null;

        var ids = new HashSet<string>(wordIds, System.StringComparer.OrdinalIgnoreCase);
        if (ids.Count == 0)
            return null;

        ulong? best = null;
        foreach (var n in sourceNotes)
        {
            if (n is null || !n.ProgenitorLink.HasValue)
                continue;
            string? sid = n.ProgenitorLink.Value.SourceWordId;
            if (sid is null || !ids.Contains(sid))
                continue;
            ulong start = n.AbsoluteStartTime;
            if (best is null || start < best.Value)
                best = start;
        }
        return best;
    }

    /// <summary>
    /// Returns the absolute start time of the first note of the
    /// <paramref name="occurrenceIndex"/>-th occurrence of the word
    /// <paramref name="wordId"/> on the surface, or null when the word has no
    /// surface notes.
    ///
    /// <para>Reprised words share their originator's id, so a word can appear on
    /// the surface several times. Chant playback is monophonic, so each
    /// occurrence is a CONTIGUOUS run of that id in time order (no other word's
    /// note falls inside it). This walks all linked notes by time and returns the
    /// first note of each maximal same-id run — exact occurrence boundaries with
    /// no proportional estimation (the estimate is what landed the cursor a note
    /// short). <paramref name="occurrenceIndex"/> is the position of the clicked
    /// leaf among the navigator's same-id leaves (document order ≈ time order for
    /// strophic/repeat material); it is clamped into range so the cursor always
    /// lands on a real note even if tree and surface disagree on the count.</para>
    /// </summary>
    public static ulong? FirstEventTickForWordOccurrence(
        IEnumerable<ZyNote> sourceNotes, string? wordId, int occurrenceIndex)
    {
        if (sourceNotes is null || string.IsNullOrEmpty(wordId))
            return null;

        var ordered = sourceNotes
            .Where(n => n is not null && n.ProgenitorLink.HasValue)
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();

        var occurrenceStarts = new List<ulong>();
        bool inRun = false;
        foreach (var n in ordered)
        {
            bool isTarget = string.Equals(
                n.ProgenitorLink!.Value.SourceWordId, wordId,
                System.StringComparison.OrdinalIgnoreCase);
            if (isTarget && !inRun)
            {
                occurrenceStarts.Add(n.AbsoluteStartTime);
                inRun = true;
            }
            else if (!isTarget)
            {
                inRun = false;
            }
        }

        if (occurrenceStarts.Count == 0)
            return null;

        int idx = occurrenceIndex < 0 ? 0
            : occurrenceIndex >= occurrenceStarts.Count ? occurrenceStarts.Count - 1
            : occurrenceIndex;
        return occurrenceStarts[idx];
    }

    /// <summary>
    /// D515 fifth amendment (2026-12-27): from the start of the first note to the end of the last
    /// of the given words, each named by its id and its place among the words of that id (from 0,
    /// told apart as <see cref="FirstEventTickForWordOccurrence"/> tells them, and like there held
    /// to the last one the notes have). Null when none of them has a note.
    /// </summary>
    public static (ulong Start, ulong End)? SpanOfWordOccurrences(
        IEnumerable<ZyNote> sourceNotes, IReadOnlyCollection<(string WordId, int Occurrence)> words)
    {
        if (sourceNotes is null || words is null || words.Count == 0) return null;

        var spans = new Dictionary<string, List<(ulong Start, ulong End)>>(System.StringComparer.OrdinalIgnoreCase);
        string? running = null;
        foreach (var n in sourceNotes.Where(n => n is not null && n.ProgenitorLink.HasValue).OrderBy(n => n.AbsoluteStartTime))
        {
            string? id = n.ProgenitorLink!.Value.SourceWordId;
            if (string.IsNullOrEmpty(id)) { running = null; continue; }
            if (!spans.TryGetValue(id, out var ofWord)) spans[id] = ofWord = new List<(ulong, ulong)>();
            ulong end = n.AbsoluteStartTime + (n.MetricChronons ?? 0UL);
            if (!string.Equals(id, running, System.StringComparison.OrdinalIgnoreCase)) ofWord.Add((n.AbsoluteStartTime, end));
            else ofWord[^1] = (ofWord[^1].Start, System.Math.Max(ofWord[^1].End, end));
            running = id;
        }

        (ulong Start, ulong End)? all = null;
        foreach (var (wordId, occurrence) in words)
        {
            if (!spans.TryGetValue(wordId, out var ofWord)) continue;
            var one = ofWord[System.Math.Clamp(occurrence, 0, ofWord.Count - 1)];
            all = all is { } a ? (System.Math.Min(a.Start, one.Start), System.Math.Max(a.End, one.End)) : one;
        }
        return all;
    }

    /// <summary>
    /// "Clean" means: every note in the span is system-generated (no manual
    /// edits) AND the span is 1:1 with the cached schematic's entry count.
    /// Anything else is "dirty" and forces a stale flag rather than an
    /// in-place rewrite.
    /// </summary>
    public static bool IsSpanClean(WordNode word, IReadOnlyList<ZyNote> span)
    {
        if (word?.LastSchematic is not { } schematic) return false;
        if (span is null || span.Count == 0) return false;
        if (span.Count != schematic.Degrees.Length) return false;

        for (int i = 0; i < span.Count; i++)
        {
            var note = span[i];
            if (note.SourceKind != EventSourceKind.Generated) return false;
            // D141: "no manual edits" — this check's stated meaning — can now
            // be seen: a Generated note the user has altered is NOT clean, so
            // the span goes stale for the regenerate flow instead of having
            // the user's edit silently rewritten in place.
            if (note.AlteredByUser) return false;
            if (note.ProgenitorLink is not { } link) return false;
            if (link.EntryIndex != i) return false;
        }

        return true;
    }

    /// <summary>
    /// In-place pitch refresh.  Returns true when every note in the span had
    /// its pitch successfully recomputed from the cached schematic; returns
    /// false (and marks the word stale) for any structural mismatch.
    ///
    /// <para>Durations and bar geometry are deliberately left alone — those
    /// are owned by the rhythm allocator and can only be regenerated through
    /// the full studio pipeline.  Pitch-only refresh is the safe subset that
    /// covers the typical "I retuned a degree" interaction and avoids
    /// silently breaking ties / bar partitioning.</para>
    /// </summary>
    public bool TryRefreshPitchesInPlace(WordNode word, IReadOnlyList<ZyNote> span)
    {
        if (word?.LastSchematic is not { } schematic
            || !IsSpanClean(word, span))
        {
            MarkStale(word);
            return false;
        }

        var contract = ModalContract.Get(schematic.Mode);
        for (int i = 0; i < span.Count; i++)
        {
            int semitoneOffset = contract.DegreeToSemitone(schematic.Degrees[i]);
            if (!schematic.SemitoneAdjustments.IsDefaultOrEmpty
                && i < schematic.SemitoneAdjustments.Length)
            {
                semitoneOffset += schematic.SemitoneAdjustments[i];
            }

            int midi = schematic.FinalisMidi + semitoneOffset;
            span[i].MidiNoteNum = midi;
        }

        ClearStale(word);
        return true;
    }

    /// <summary>Flags a word as needing a full studio regenerate.</summary>
    public void MarkStale(WordNode? word)
    {
        if (word is null) return;
        word.IsSurfaceStale = true;
        _tracker.MarkStale(word.Id.ToString("N"));
    }

    /// <summary>Clears the stale flag on a word and the shared tracker.</summary>
    public void ClearStale(WordNode? word)
    {
        if (word is null) return;
        word.IsSurfaceStale = false;
        _tracker.ClearStale(word.Id.ToString("N"));
    }
}
