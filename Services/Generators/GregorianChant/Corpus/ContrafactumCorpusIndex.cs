using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus;

/// <summary>
/// Sliding-window inverted index over <see cref="ChantCorpus"/>, keyed by
/// (mode, scale-degree tuple). Supports random lookup of corpus locations
/// whose notes match a given pitch substring, so the contrafactum mechanism
/// can harvest the surrounding rhythm/accent annotation from the matched
/// corpus passage.
///
/// <para><b>Key shape.</b> Degrees are stored in the schematic convention
/// (finalis = 0, each ascending diatonic step = +1, octave = +7). The corpus
/// natively uses 1-based degrees relative to the modal final; we subtract 1
/// at index-build time so query callers can pass <see cref="Models.ChantSchematic.Degrees"/>
/// verbatim.</para>
///
/// <para><b>Index sizing.</b> For the ~2,300-chant corpus (~230 K total notes)
/// the combined length-2 and length-3 indexes fit in roughly 5 MB. Built
/// lazily on first access so corpus hydration stays unchanged.</para>
///
/// <para><b>Robustness boundaries.</b> The index is read-only against
/// <see cref="ChantCorpus"/>. Lookup misses return false; the caller is
/// expected to fall back to its non-contrafactum path on a miss so that
/// failure to find a match never degrades the rest of the pipeline.</para>
/// </summary>
public sealed class ContrafactumCorpusIndex
{
    /// <summary>
    /// A single corpus match for a queried pitch tuple. <see cref="GlobalOffset"/>
    /// is the index into <see cref="ChantCorpus.Notes"/> of the first note of
    /// the matched window. The window length is implied by the index that
    /// produced the location (2 or 3, matching the query).
    /// </summary>
    public readonly record struct CorpusLocation(int GlobalOffset);

    private static readonly Lazy<ContrafactumCorpusIndex> _lazy =
        new(() => Build(ChantCorpus.Instance));

    /// <summary>
    /// Process-wide singleton, built lazily on first access from
    /// <see cref="ChantCorpus.Instance"/>.
    /// </summary>
    public static ContrafactumCorpusIndex Instance => _lazy.Value;

    // Locations are stored as int[] per bucket (compact, immutable after build).
    // Outer dict: (mode, p1, p2) → array of global offsets.
    private readonly Dictionary<(int mode, int p1, int p2), int[]> _index2;
    private readonly Dictionary<(int mode, int p1, int p2, int p3), int[]> _index3;

    // Pitch-blind fallback: every length-2 / length-3 window offset for a mode,
    // regardless of its pitches. Lets the contrafactum borrower harvest *a* rhythm
    // when no passage shares the fragment's exact pitches — the borrow only needs a
    // new accent/rhythm pattern, not a pitch twin.
    private readonly Dictionary<int, int[]> _anyByMode2;
    private readonly Dictionary<int, int[]> _anyByMode3;

    private ContrafactumCorpusIndex(
        Dictionary<(int, int, int), int[]> index2,
        Dictionary<(int, int, int, int), int[]> index3,
        Dictionary<int, int[]> anyByMode2,
        Dictionary<int, int[]> anyByMode3)
    {
        _index2 = index2;
        _index3 = index3;
        _anyByMode2 = anyByMode2;
        _anyByMode3 = anyByMode3;
    }

    /// <summary>
    /// Total number of indexed length-2 window positions across the corpus.
    /// Exposed for diagnostics; not used in normal lookup paths.
    /// </summary>
    public int Length2EntryCount
    {
        get
        {
            int total = 0;
            foreach (var list in _index2.Values) total += list.Length;
            return total;
        }
    }

    /// <summary>
    /// Total number of indexed length-3 window positions across the corpus.
    /// </summary>
    public int Length3EntryCount
    {
        get
        {
            int total = 0;
            foreach (var list in _index3.Values) total += list.Length;
            return total;
        }
    }

    /// <summary>
    /// Number of distinct (mode, 2-tuple) buckets that contain at least one location.
    /// </summary>
    public int Length2KeyCount => _index2.Count;

    /// <summary>
    /// Number of distinct (mode, 3-tuple) buckets that contain at least one location.
    /// </summary>
    public int Length3KeyCount => _index3.Count;

    /// <summary>
    /// Find a random corpus location whose notes match the given scale-degree
    /// sequence in the given mode. Pitches use schematic-convention degrees
    /// (finalis = 0).
    /// </summary>
    /// <param name="mode">Modal context (1–8).</param>
    /// <param name="pitches">Scale-degree sequence of length 2 or 3.</param>
    /// <param name="rng">Random source used to pick among equally-good matches.</param>
    /// <param name="location">Set to a uniformly-random matching location on hit.</param>
    /// <returns>True if at least one match exists; false otherwise.</returns>
    public bool TryFind(int mode, ReadOnlySpan<int> pitches, Random rng, out CorpusLocation location)
    {
        ArgumentNullException.ThrowIfNull(rng);
        location = default;

        if (pitches.Length == 2)
        {
            if (_index2.TryGetValue((mode, pitches[0], pitches[1]), out var list) && list.Length > 0)
            {
                location = new CorpusLocation(list[rng.Next(list.Length)]);
                return true;
            }
            return false;
        }

        if (pitches.Length == 3)
        {
            if (_index3.TryGetValue((mode, pitches[0], pitches[1], pitches[2]), out var list) && list.Length > 0)
            {
                location = new CorpusLocation(list[rng.Next(list.Length)]);
                return true;
            }
            return false;
        }

        return false;
    }

    /// <summary>
    /// Find a random corpus window of the given length (2 or 3) in the given mode,
    /// IGNORING pitch. The pitch-blind fallback for the contrafactum borrower: when
    /// no passage shares a fragment's exact pitches, any same-length window in the
    /// mode still supplies a usable rhythm/accent pattern. Returns false only when
    /// the mode has no windows of that length at all.
    /// </summary>
    public bool TryFindAny(int mode, int length, Random rng, out CorpusLocation location)
    {
        ArgumentNullException.ThrowIfNull(rng);
        location = default;

        var table = length switch { 2 => _anyByMode2, 3 => _anyByMode3, _ => null };
        if (table is null) return false;
        if (!table.TryGetValue(mode, out var offsets) || offsets.Length == 0) return false;

        location = new CorpusLocation(offsets[rng.Next(offsets.Length)]);
        return true;
    }

    /// <summary>
    /// Returns the corpus notes (including their <see cref="ChantNoteFlags"/>)
    /// for a previously-found location, given the window length used in the
    /// query that produced it. Returns empty when the slice would walk off
    /// the corpus array.
    /// </summary>
    public ReadOnlySpan<ChantNote> ReadWindow(CorpusLocation location, int length)
    {
        var notes = ChantCorpus.Instance.Notes.Span;
        if (location.GlobalOffset < 0 || length <= 0) return [];
        if (location.GlobalOffset + length > notes.Length) return [];
        return notes.Slice(location.GlobalOffset, length);
    }

    /// <summary>
    /// Build the index from the given corpus. Walks every melody once and
    /// emits all length-2 and length-3 sliding windows. Build time is linear
    /// in corpus note count; cost is amortized via lazy <see cref="Instance"/>.
    /// </summary>
    public static ContrafactumCorpusIndex Build(ChantCorpus corpus)
    {
        ArgumentNullException.ThrowIfNull(corpus);

        var staging2 = new Dictionary<(int, int, int), List<int>>();
        var staging3 = new Dictionary<(int, int, int, int), List<int>>();
        var stagingAny2 = new Dictionary<int, List<int>>();
        var stagingAny3 = new Dictionary<int, List<int>>();
        var notes = corpus.Notes.Span;

        static void AddAny(Dictionary<int, List<int>> table, int mode, int offset)
        {
            if (!table.TryGetValue(mode, out var list))
            {
                list = new List<int>();
                table[mode] = list;
            }
            list.Add(offset);
        }

        foreach (var melodyRef in corpus.Melodies.Values)
        {
            int mode = melodyRef.Mode;
            int offset = melodyRef.Offset;
            int len = melodyRef.Length;

            // Length-2 windows
            for (int i = 0; i + 2 <= len; i++)
            {
                int d1 = notes[offset + i].Degree - 1;
                int d2 = notes[offset + i + 1].Degree - 1;
                var key = (mode, d1, d2);
                if (!staging2.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    staging2[key] = list;
                }
                list.Add(offset + i);
                AddAny(stagingAny2, mode, offset + i);
            }

            // Length-3 windows
            for (int i = 0; i + 3 <= len; i++)
            {
                int d1 = notes[offset + i].Degree - 1;
                int d2 = notes[offset + i + 1].Degree - 1;
                int d3 = notes[offset + i + 2].Degree - 1;
                var key = (mode, d1, d2, d3);
                if (!staging3.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    staging3[key] = list;
                }
                list.Add(offset + i);
                AddAny(stagingAny3, mode, offset + i);
            }
        }

        // Freeze: convert each staging list to a compact int[].
        var index2 = new Dictionary<(int, int, int), int[]>(staging2.Count);
        foreach (var (k, v) in staging2) index2[k] = v.ToArray();

        var index3 = new Dictionary<(int, int, int, int), int[]>(staging3.Count);
        foreach (var (k, v) in staging3) index3[k] = v.ToArray();

        var anyByMode2 = new Dictionary<int, int[]>(stagingAny2.Count);
        foreach (var (k, v) in stagingAny2) anyByMode2[k] = v.ToArray();

        var anyByMode3 = new Dictionary<int, int[]>(stagingAny3.Count);
        foreach (var (k, v) in stagingAny3) anyByMode3[k] = v.ToArray();

        return new ContrafactumCorpusIndex(index2, index3, anyByMode2, anyByMode3);
    }
}
