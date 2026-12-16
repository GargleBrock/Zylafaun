using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Words;

/// <summary>
/// Where a stored word stood in its chant — the ONLY trace of its place the store keeps
/// (D288 second amendment: "initium, internal, mediation, and cadence"). Values are written
/// to the store file by name.
/// </summary>
public enum WordStorePosition
{
    /// <summary>A word of the chant's opening, up to the first tenor contact, one text word at a time (D288 third amendment).</summary>
    Initium,
    /// <summary>Any other interior word: Body and Tenor words (the finer kinds are read from the word's own notes at use).</summary>
    Internal,
    /// <summary>A word ending an interior phrase, the full closes on the final included.</summary>
    Mediation,
    /// <summary>The chant's last word.</summary>
    Cadence,
}

/// <summary>
/// One stored word (D288 first and second amendments, D374): its notes as diatonic degrees
/// from the mode's final, its syllable grouping (note counts per syllable, D374 first
/// amendment — no timing is stored), its position label and mode, how many times it occurs
/// across the corpus, and in how many different chants. No source melody, no place in a
/// melody beyond the label, no neighbour: identical words are one entry with a count.
/// </summary>
public sealed record WordStoreEntry(
    WordStorePosition Position,
    int Mode,
    ImmutableArray<int> Degrees,
    ImmutableArray<int> Syllables,
    int Count,
    int Chants);

/// <summary>
/// The word store (D288 first to fourth amendments; D374): words cut loose from the corpus,
/// from which the Realization Vector's Centonization end draws whole words (D375). Shipped as
/// <c>Resources\WordStore\word-store.json</c> beside the app, written by the
/// <c>WordStoreTests</c> development run (<see cref="WordStoreBuilder.OutputPathVariable"/>).
/// </summary>
public sealed class WordStore
{
    public const string FileName = "word-store.json";

    /// <summary>The folder the app ships the store in.</summary>
    public static string DefaultFolder => Path.Combine(AppContext.BaseDirectory, "Resources", "WordStore");

    private static readonly Lazy<WordStore?> ShippedStore = new(() => Read(Path.Combine(DefaultFolder, FileName)));

    /// <summary>The shipped store, or null when the file is missing or unreadable (logged to the Inspector).</summary>
    public static WordStore? Shipped => ShippedStore.Value;

    /// <summary>
    /// D288 second amendment item 3: the cross-chant frequency floor — when on, only words
    /// found in at least <see cref="FrequencyFloorChants"/> different chants are drawn. A
    /// store-wide switch, OFF by default.
    /// </summary>
    public static bool FrequencyFloorOn { get; set; }

    /// <summary>The frequency floor's threshold in chants (3 by default, adjustable).</summary>
    public static int FrequencyFloorChants { get; set; } = 3;

    /// <summary>
    /// D294 thirtieth amendment: a closing word (Cadence or Mediation) is drawn from the store
    /// only where the mode's store holds at least this many distinct words of that position;
    /// a thinner mode falls to the cadence cells and the walker. A knob; 30 by default (the
    /// session's value, his to change), so that the modes the ruling names as thin — 4, 5 and
    /// 6 for the chant's last word — fall to the cells.
    /// </summary>
    public static int MinDistinctClosingWords { get; set; } = 30;

    private readonly Dictionary<(WordStorePosition, int), ImmutableArray<WordStoreEntry>> _byKey;

    public WordStore(IEnumerable<WordStoreEntry> entries, int maxSharePercent)
    {
        Entries = [.. entries];
        MaxSharePercent = maxSharePercent;
        _byKey = Entries.GroupBy(e => (e.Position, e.Mode))
            .ToDictionary(g => g.Key, g => g.ToImmutableArray());
    }

    /// <summary>Every stored word.</summary>
    public ImmutableArray<WordStoreEntry> Entries { get; }

    /// <summary>The build's quarter rule (D288 fourth amendment): no word of this share of its chant's notes or more is stored.</summary>
    public int MaxSharePercent { get; }

    /// <summary>The stored words of one position in one mode, the frequency floor applied when on.</summary>
    public IReadOnlyList<WordStoreEntry> Lookup(WordStorePosition position, int mode)
    {
        if (!_byKey.TryGetValue((position, mode), out var list)) return [];
        if (!FrequencyFloorOn) return list;
        int floor = FrequencyFloorChants;
        return list.Where(e => e.Chants >= floor).ToList();
    }

    /// <summary>
    /// The store position a studio word of this kind draws from, or null when the kind has
    /// no stored counterpart and is always made (session's mapping, his to change): the
    /// openings are Initium; Body, Tenor, Flexa and InternalMelisma words are Internal; a
    /// Mediatio is Mediation; a Termination-family close is Cadence when it ends the unit
    /// and Mediation otherwise (an interior close on the final, D288 second amendment item 1).
    /// The verse, closing-formula, melisma-appendage and connective kinds are generated only
    /// (D294 forty-eighth to fiftieth amendments) or have no stored counterpart.
    /// </summary>
    public static WordStorePosition? PositionOf(MelodicSegmentKind kind, bool endsUnit) => kind switch
    {
        MelodicSegmentKind.Initium or MelodicSegmentKind.HighOpening => WordStorePosition.Initium,
        MelodicSegmentKind.Body or MelodicSegmentKind.Tenor
            or MelodicSegmentKind.Flexa or MelodicSegmentKind.InternalMelisma => WordStorePosition.Internal,
        MelodicSegmentKind.Mediatio => WordStorePosition.Mediation,
        MelodicSegmentKind.Termination or MelodicSegmentKind.SoftDescentClosure
            or MelodicSegmentKind.FinalisLandingClosure or MelodicSegmentKind.EmphaticFinalisLandingClosure
            => endsUnit ? WordStorePosition.Cadence : WordStorePosition.Mediation,
        _ => null,
    };

    /// <summary>Reads a store file; null (logged) when it is missing or cannot be read.</summary>
    public static WordStore? Read(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                TraceLogger.LogInspectorEvent("WordStore", $"the word store is not in {Path.GetDirectoryName(path)}; Centonization words are made as at the Stochastic end.");
                return null;
            }
            return WordStoreBuilder.Deserialize(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException or InvalidOperationException)
        {
            TraceLogger.LogInspectorEvent("WordStore", $"the word store could not be read ({ex.Message}); Centonization words are made as at the Stochastic end.");
            return null;
        }
    }
}
