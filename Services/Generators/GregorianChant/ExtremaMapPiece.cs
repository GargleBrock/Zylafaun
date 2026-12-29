using Zylafaun.Models;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// What the chant studio's Extrema Map shows of a generated piece, on the piece's own
/// timeline (his answer 2026-11-08: "a measure number every fifth bar plus a black vertical
/// line at every chant unit and a lighter line at the end of every phrase"). The emissions are
/// placed exactly as the studio's merge places them — the first at 0, each next one after the
/// last note of the one before plus its verse-end rest — so the map's places, its bar scale
/// and its lines agree with the score.
/// </summary>
public sealed record ExtremaMapPiece(
    ulong TotalChronons,
    IReadOnlyList<ulong> UnitStarts,
    IReadOnlyList<ulong> PhraseEnds,
    IReadOnlyList<(ulong Start, int Midi)> Maxima)
{
    /// <summary>
    /// Reads the piece from its emissions. <paramref name="interChantRest"/> is the suite's
    /// verse-end rest, used where an emission carries none of its own (as the merge does).
    /// Null when there is nothing to show.
    /// </summary>
    public static ExtremaMapPiece? From(
        IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> unitResults,
        IReadOnlyList<SurfaceEmission> emissions,
        ulong barWidth,
        ulong interChantRest)
    {
        if (emissions is null || emissions.Count == 0 || barWidth == 0)
            return null;

        // Where each emission begins on the piece's timeline, as the merge places it.
        var starts = new List<ulong>(emissions.Count);
        ulong cursor = 0, pieceEnd = 0;
        foreach (var emission in emissions)
        {
            starts.Add(cursor);
            ulong contentEnd = cursor + ChantMelodyGenerator.ContentEndChronons(emission, barWidth);
            pieceEnd = contentEnd;
            ulong gap = emission.InterUnitRestChronons > 0 ? emission.InterUnitRestChronons : interChantRest;
            cursor = contentEnd + gap;
        }
        if (pieceEnd == 0)
            return null;

        // Every note on the piece's timeline, by emission, in time order.
        var notesByEmission = new List<List<(ulong Start, ulong End, ChannelEvent Note)>>(emissions.Count);
        for (int i = 0; i < emissions.Count; i++)
        {
            var notes = new List<(ulong Start, ulong End, ChannelEvent Note)>();
            var bars = emissions[i].Bars;
            for (int b = 0; b < bars.Length; b++)
            {
                ulong barOrigin = starts[i] + (ulong)b * barWidth;
                foreach (var evt in bars[b].Events)
                {
                    if (evt is not (ZyNote or ZyAMNote)) continue;
                    ulong s = barOrigin + evt.StartTime;
                    notes.Add((s, s + (evt.MetricChronons ?? 0UL), evt));
                }
            }
            notes.Sort((a, c) => a.Start.CompareTo(c.Start));
            notesByEmission.Add(notes);
        }

        var maxima = new List<(ulong Start, int Midi)>();
        for (int i = 0; i < emissions.Count; i++)
            foreach (var m in emissions[i].RelativeLocalMaxima)
                maxima.Add((starts[i] + m.ChrononStart, m.MidiPitch));

        if (maxima.Count == 0)
        {
            // Fallback for visibility: simple local peaks of the note stream when the strict
            // relative-maxima tracking produced none for this melody.
            var stream = notesByEmission.SelectMany(n => n).Select(n => (n.Start, Midi: MidiOf(n.Note))).ToList();
            for (int i = 1; i < stream.Count - 1; i++)
            {
                int prev = stream[i - 1].Midi, current = stream[i].Midi, next = stream[i + 1].Midi;
                if (current >= prev && current >= next && (current > prev || current > next))
                    maxima.Add((stream[i].Start, current));
            }
            if (maxima.Count == 0 && stream.Count > 0)
            {
                var highest = stream.OrderByDescending(p => p.Midi).First();
                maxima.Add((highest.Start, highest.Midi));
            }
        }

        // Where each phrase's last note ends. A phrase's last word is found by its schematic;
        // the ends are gathered per emission, because a literal repeat's notes point at its
        // source unit's words.
        var phraseOfLastWord = new Dictionary<Guid, (int Unit, int Phrase)>();
        for (int u = 0; u < unitResults.Count; u++)
        {
            var unit = unitResults[u];
            if (unit.Words.Count == 0) continue;
            IReadOnlyList<int> phraseStarts = unit.PhraseStartIndices is { Count: > 0 } ps ? ps : new[] { 0 };
            for (int p = 0; p < phraseStarts.Count; p++)
            {
                int lastWord = p + 1 < phraseStarts.Count ? phraseStarts[p + 1] - 1 : unit.Words.Count - 1;
                if (lastWord >= 0 && lastWord < unit.Words.Count)
                    phraseOfLastWord[unit.Words[lastWord].Schematic.SchematicId] = (u, p);
            }
        }
        var phraseEnds = new List<ulong>();
        foreach (var notes in notesByEmission)
        {
            var endByPhrase = new Dictionary<(int Unit, int Phrase), ulong>();
            foreach (var (_, end, note) in notes)
            {
                if (note.ProgenitorLink is { } link
                    && phraseOfLastWord.TryGetValue(link.SchematicId, out var key)
                    && (!endByPhrase.TryGetValue(key, out var known) || end > known))
                    endByPhrase[key] = end;
            }
            phraseEnds.AddRange(endByPhrase.Values.OrderBy(e => e));
        }

        return new ExtremaMapPiece(pieceEnd, starts, phraseEnds, maxima);
    }

    /// <summary>The map of a piece made of only some of these measures (C215): what stands in a
    /// measure left out is left out here.</summary>
    internal ExtremaMapPiece Taken(ChantStudio.MeasureSelection selection)
        => new(
            selection.PlaceOfEnd(TotalChronons) ?? selection.Taken(0, TotalChronons).Select(t => t.Start + t.Length).DefaultIfEmpty(1UL).Max(),
            [0UL],
            PhraseEnds.Select(selection.PlaceOfEnd).OfType<ulong>().OrderBy(e => e).ToList(),
            Maxima.Select(m => (Place: selection.PlaceOf(m.Start), m.Midi)).Where(m => m.Place is not null)
                .Select(m => (m.Place!.Value, m.Midi)).OrderBy(m => m.Item1).ToList());

    private static int MidiOf(ChannelEvent note) => note switch
    {
        ZyNote n => n.MidiNoteNum,
        ZyAMNote a => a.MidiNoteNum,
        _ => 0,
    };
}
