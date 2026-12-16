using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;

namespace PalestrinaAnalysis;

// Merging two corpus sources that overlap, per ruling D176: "the larger corpus should contain
// the 37 if they're distinct from it."
//
// WHY THE UNIT IS THE WORK AND NOT THE MOVEMENT. The two sources segment the same Mass
// differently — the MIDI corpus gives Missa Brevis as 7 movements, the kern corpus as 8,
// because kern separates sections (Pleni, Hosanna, Benedictus) that the MIDI transcription
// runs together. Matching movement to movement across two segmentations would leave a MIDI
// Sanctus standing beside a kern Sanctus that had been split in two, and the same music would
// be counted twice. So a WORK is contested or it is not, and the losing source's movements all
// go. Movements are still listed individually in the report, because that is what the reader
// needs to check the decision.
//
// NOTHING IS DROPPED SILENTLY. Every movement of every contested work appears in the report
// and in corpus_overlap.csv with the decision made about it and the reason.

public sealed record OverlapRow(
    string Work,
    string NormalizedWork,
    string Decision,
    string Source,
    string RelPath,
    string Movement,
    int Voices,
    int Notes,
    string Reason);

public sealed class MergeResult
{
    public required List<Movement> Kept;
    public required List<OverlapRow> Rows;
    public required List<string> Summary;
    public int ContestedWorks;
    public int DroppedMovements;
    public int DroppedNotes;
}

public static class CorpusMerge
{
    /// <summary>Resolve overlap between sources. Works held by only one source are kept
    /// untouched; a work held by more than one keeps exactly one source's movements.</summary>
    public static MergeResult Apply(List<Movement> movements)
    {
        var rows = new List<OverlapRow>();
        var kept = new List<Movement>();
        var summary = new List<string>();
        int contested = 0, droppedMovements = 0, droppedNotes = 0;

        foreach (var work in movements.GroupBy(m => Normalize(m.Mass)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var bySource = work.GroupBy(m => m.Source).ToList();
            if (bySource.Count == 1)
            {
                kept.AddRange(work);
                continue;
            }

            contested++;
            string winner = ChooseSource(bySource, out string reason);

            foreach (var src in bySource.OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                bool wins = src.Key == winner;
                foreach (var m in src.OrderBy(m => m.RelPath, StringComparer.Ordinal))
                {
                    int notes = m.Voices.Sum(v => v.Notes.Count);
                    rows.Add(new OverlapRow(
                        Work: m.Mass,
                        NormalizedWork: work.Key,
                        Decision: wins ? "kept" : "dropped",
                        Source: m.Source,
                        RelPath: m.RelPath,
                        Movement: m.Title.Length > 0 ? m.Title : m.Name,
                        Voices: m.Voices.Count,
                        Notes: notes,
                        Reason: wins ? reason : $"superseded by {winner}: {reason}"));

                    if (wins) kept.Add(m);
                    else { droppedMovements++; droppedNotes += notes; }
                }
            }

            var parts = bySource.OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => $"{g.Key} {g.Count()}mv" + (g.Key == winner ? " KEPT" : " dropped"));
            summary.Add($"{work.First().Mass}: {string.Join(", ", parts)} — {reason}");
        }

        kept.Sort((a, b) => string.CompareOrdinal(a.RelPath, b.RelPath));

        return new MergeResult
        {
            Kept = kept,
            Rows = rows,
            Summary = summary,
            ContestedWorks = contested,
            DroppedMovements = droppedMovements,
            DroppedNotes = droppedNotes,
        };
    }

    /// <summary>Which source survives a contested work. Spelling decides it: an encoding that
    /// records how each note was written carries strictly more than one that records only a
    /// pitch number, and that information cannot be recovered afterwards. Where that does not
    /// separate them, the source with more movements of the work wins, on the reasoning that
    /// it has segmented the work more finely rather than run sections together.</summary>
    static string ChooseSource(List<IGrouping<string, Movement>> bySource, out string reason)
    {
        var spelled = bySource.Where(g => g.All(m => m.HasSpelling)).ToList();
        if (spelled.Count == 1)
        {
            reason = "carries note spelling; the other source does not";
            return spelled[0].Key;
        }

        var best = bySource.OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First();
        reason = spelled.Count == 0
            ? "no source spells this work; kept the one with more movements"
            : "both sources spell this work; kept the one with more movements";
        return best.Key;
    }

    /// <summary>Work titles as written by two different hands do not match on their own. This
    /// strips what varies without touching what identifies: case, diacritics, punctuation, a
    /// leading "missa", and the i/j alternation — the MIDI corpus writes "Nasce la gioja mia"
    /// where the kern corpus writes "gioia", and they are the same Mass.</summary>
    public static string Normalize(string work)
    {
        string s = work.Replace('_', ' ').Replace('/', ' ').Replace('\\', ' ');
        s = s.Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder();
        foreach (char c in s)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char lower = char.ToLowerInvariant(c);
            if (char.IsLetterOrDigit(lower)) sb.Append(lower == 'j' ? 'i' : lower);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }

        string norm = sb.ToString().Trim();
        if (norm.StartsWith("missa ", StringComparison.Ordinal)) norm = norm[6..];
        return norm;
    }
}
