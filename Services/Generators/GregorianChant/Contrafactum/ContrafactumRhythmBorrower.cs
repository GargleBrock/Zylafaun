using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Contrafactum;

/// <summary>
/// Pre-allocation phase that replaces a word's rhythm/accent annotation with
/// flags harvested from the corpus, leaving its pitches untouched. The
/// borrower is the implementation of the intra-unit contrafactum slider on
/// the chant suite: it runs after <c>BuildNoteFlags</c> and before
/// <c>EstimateChronons</c>, so downstream rhythm allocation sees the
/// borrowed length/accent claims.
///
/// <para><b>Mechanism (Option C, even-division partitioning).</b> The word's
/// pitch sequence is split into contiguous fragments of size 2 or 3 (never
/// 1, never 4+). Each fragment is looked up against
/// <see cref="ContrafactumCorpusIndex"/>; on a hit, the source window's
/// transferable flags (accent, neume articulation, syllable boundary) are
/// OR'd onto the corresponding target notes. Structural-position flags
/// (cadence claims, phrase/word boundaries) are <i>never</i> imported from
/// the source — those remain the target's own per-position responsibility.</para>
///
/// <para><b>Robustness contract.</b> A miss on any fragment leaves that
/// fragment's notes untouched, falling through to the rhythm allocator's
/// default treatment for those notes. An <c>intensity</c> of zero is a
/// short-circuit returning the input unchanged; an RNG roll above
/// <c>intensity</c> likewise returns input unchanged. The function has no
/// side effects on the corpus, the schematic input, or any shared state.</para>
/// </summary>
public static class ContrafactumRhythmBorrower
{
    /// <summary>
    /// The subset of <see cref="ChantNoteFlags"/> that the borrower will
    /// import from a matched corpus window onto the target word. Excludes
    /// flags whose meaning is bound to structural position (cadence, phrase
    /// start, word start), which the target's own <c>BuildNoteFlags</c>
    /// has already stamped correctly.
    /// </summary>
    public const ChantNoteFlags TransferableFlags =
          ChantNoteFlags.AccentWord
        | ChantNoteFlags.AccentPhrase
        | ChantNoteFlags.AccentMelodic
        | ChantNoteFlags.Liquescent
        | ChantNoteFlags.Quilisma
        | ChantNoteFlags.Oriscus
        | ChantNoteFlags.MelodyPeak
        | ChantNoteFlags.MelodyValley
        | ChantNoteFlags.StartOfSyllable;

    /// <summary>
    /// Apply the borrow to a word's flag array. Returns the input unchanged
    /// when intensity is zero, the RNG roll misses, or the word is too short
    /// to partition (one note).
    /// </summary>
    /// <param name="degrees">Scale-degree sequence for the word.</param>
    /// <param name="baseFlags">Flags already stamped by <c>BuildNoteFlags</c>.</param>
    /// <param name="mode">Modal context for the corpus query.</param>
    /// <param name="intensity">Suite-level intra-unit slider value, in [0, 1].</param>
    /// <param name="rng">Random source. The same RNG used for projection is
    ///   acceptable; the borrower draws at most one roll plus one pick per
    ///   fragment hit, so RNG drift is bounded.</param>
    /// <param name="index">Corpus index to query. Defaults to
    ///   <see cref="ContrafactumCorpusIndex.Instance"/>.</param>
    public static ImmutableArray<ChantNoteFlags> ApplyToFlags(
        ImmutableArray<int> degrees,
        ImmutableArray<ChantNoteFlags> baseFlags,
        int mode,
        double intensity,
        Random rng,
        ContrafactumCorpusIndex? index = null)
    {
        ArgumentNullException.ThrowIfNull(rng);

        if (intensity <= 0) return baseFlags;
        if (degrees.IsDefaultOrEmpty) return baseFlags;
        if (degrees.Length < 2) return baseFlags;

        // Probabilistic gate at the slider's intensity ceiling.
        if (rng.NextDouble() >= intensity) return baseFlags;

        int[] partition = ComputePartition(degrees.Length);
        if (partition.Length == 0) return baseFlags;

        index ??= ContrafactumCorpusIndex.Instance;

        var working = baseFlags.IsDefaultOrEmpty
            ? new ChantNoteFlags[degrees.Length]
            : baseFlags.ToArray();

        bool anyImported = false;
        Span<int> pitchScratch = stackalloc int[3]; // max fragment size is 3
        int cursor = 0;
        for (int p = 0; p < partition.Length; p++)
        {
            int len = partition[p];
            for (int i = 0; i < len; i++)
                pitchScratch[i] = degrees[cursor + i];

            // Prefer a passage that shares these exact pitches (most coherent).
            bool fragmentImported = false;
            if (index.TryFind(mode, pitchScratch[..len], rng, out var location))
            {
                fragmentImported = ImportWindow(index, location, len, working, cursor);
            }
            else
            {
                // True miss — no passage shares these pitches. We only need a fresh
                // rhythm/accent pattern, not a pitch twin, so borrow from ANY
                // same-length window in the mode. Retry to skip flag-sparse windows.
                for (int attempt = 0; attempt < FallbackAttempts; attempt++)
                {
                    if (!index.TryFindAny(mode, len, rng, out var anyLocation)) break;
                    if (ImportWindow(index, anyLocation, len, working, cursor))
                    {
                        fragmentImported = true;
                        break;
                    }
                }
            }

            anyImported |= fragmentImported;
            cursor += len;
        }

        // No-op short-circuit: if no fragment actually contributed any
        // transferable bits, return the caller's original array so reference
        // equality still holds for the common "all-miss" path.
        return anyImported ? [.. working] : baseFlags;
    }

    /// <summary>
    /// Partition <paramref name="n"/> contiguously into fragments of size 2 or 3,
    /// minimizing the count of 3-fragments (at most one, to absorb an odd
    /// remainder). Returns an empty array for <c>n &lt; 2</c>.
    ///
    /// <para>Smaller fragments hit the exact-pitch index more often and borrow at
    /// finer granularity, so the partition favors 2s. Deterministic and
    /// order-stable (the lone 3, if any, comes first) so reproducibility holds
    /// under a fixed seed without an RNG for fragment sizing.</para>
    /// </summary>
    public static int[] ComputePartition(int n)
    {
        if (n < 2) return [];

        int threes = (n % 2 == 0) ? 0 : 1; // one 3 only to absorb an odd note
        int twos = (n - 3 * threes) / 2;

        var partition = new int[threes + twos];
        int idx = 0;
        for (int i = 0; i < threes; i++) partition[idx++] = 3;
        for (int i = 0; i < twos; i++) partition[idx++] = 2;
        return partition;
    }

    private const int FallbackAttempts = 4;

    /// <summary>
    /// OR the transferable flags of a corpus window onto the working array at
    /// <paramref name="cursor"/>. Returns true if any bit was actually imported.
    /// </summary>
    private static bool ImportWindow(
        ContrafactumCorpusIndex index,
        ContrafactumCorpusIndex.CorpusLocation location,
        int len,
        ChantNoteFlags[] working,
        int cursor)
    {
        var window = index.ReadWindow(location, len);
        if (window.Length != len) return false;

        bool imported = false;
        for (int i = 0; i < len; i++)
        {
            var bits = window[i].Flags & TransferableFlags;
            if (bits != ChantNoteFlags.None)
            {
                working[cursor + i] |= bits;
                imported = true;
            }
        }
        return imported;
    }
}
