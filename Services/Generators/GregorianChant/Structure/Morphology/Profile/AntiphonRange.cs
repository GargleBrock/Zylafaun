using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// D294 hundredth amendment: what the Cantus Database folder's antiphons of one mode hold
/// about their RANGE — each antiphon's lowest and highest notes (degrees from the final),
/// its number of words (the corpus classifier's words), how often it sounds its highest
/// note — and how many antiphons share all four (<see cref="Count"/>). Written to JSON as
/// <c>[low, high, words, top soundings, count]</c>.
/// </summary>
[JsonConverter(typeof(AntiphonRangeEntryJsonConverter))]
public readonly record struct AntiphonRangeEntry(int Low, int High, int Words, int TopSoundings, double Count);

/// <summary>Reads and writes an <see cref="AntiphonRangeEntry"/> as a five-number array.</summary>
public sealed class AntiphonRangeEntryJsonConverter : JsonConverter<AntiphonRangeEntry>
{
    public override AntiphonRangeEntry Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("an antiphon range is a five-number array");
        reader.Read(); int low = reader.GetInt32();
        reader.Read(); int high = reader.GetInt32();
        reader.Read(); int words = reader.GetInt32();
        reader.Read(); int top = reader.GetInt32();
        reader.Read(); double count = reader.GetDouble();
        reader.Read();
        if (reader.TokenType != JsonTokenType.EndArray) throw new JsonException("an antiphon range is a five-number array");
        return new AntiphonRangeEntry(low, high, words, top, count);
    }

    public override void Write(Utf8JsonWriter writer, AntiphonRangeEntry e, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(e.Low);
        writer.WriteNumberValue(e.High);
        writer.WriteNumberValue(e.Words);
        writer.WriteNumberValue(e.TopSoundings);
        writer.WriteNumberValue(e.Count);
        writer.WriteEndArray();
    }
}

/// <summary>Counts from one note, as <see cref="RegisterCounts"/>, written compactly as
/// <c>[from, count0, count1, …]</c> (the hundredth amendment's tables are many).</summary>
[JsonConverter(typeof(NoteCountsJsonConverter))]
public readonly record struct NoteCounts(int From, ImmutableArray<double> Counts);

/// <summary>Reads and writes <see cref="NoteCounts"/> as one array, the note first.</summary>
public sealed class NoteCountsJsonConverter : JsonConverter<NoteCounts>
{
    public override NoteCounts Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("note counts are an array, the note first");
        reader.Read();
        int from = reader.GetInt32();
        var counts = ImmutableArray.CreateBuilder<double>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) counts.Add(reader.GetDouble());
        return new NoteCounts(from, counts.ToImmutable());
    }

    public override void Write(Utf8JsonWriter writer, NoteCounts c, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(c.From);
        foreach (double v in c.Counts) writer.WriteNumberValue(v);
        writer.WriteEndArray();
    }
}

/// <summary>
/// D294 hundredth amendment: the register tables of <see cref="WordRegisterTables"/> counted
/// again in the antiphons of one RANGE only (those whose lowest note is <see cref="Low"/> and
/// highest <see cref="High"/>), and each word's first and last notes in them.
/// </summary>
public sealed record RangeRegisterCounts
{
    public required int Low { get; init; }
    public required int High { get; init; }
    public required ImmutableArray<NoteCounts> ReachBelow { get; init; }
    public required ImmutableArray<NoteCounts> ReachAbove { get; init; }
    public required ImmutableArray<NoteCounts> JoinFrom { get; init; }
    public required ImmutableArray<NoteCounts> MoveFrom { get; init; }

    /// <summary>Every word's first note (degrees from the final, within an octave and a fifth).</summary>
    public required ImmutableArray<WeightedCount> FirstNote { get; init; }

    /// <summary>Every word's last note.</summary>
    public required ImmutableArray<WeightedCount> LastNote { get; init; }
}

/// <summary>
/// D294 hundredth amendment: THE RANGE DRAWN FOR ONE ANTIPHON while it is made — the real
/// antiphon it was drawn from, the lowest and highest notes the made antiphon must reach, and,
/// with the second switch, how often it may sound its highest note.
/// </summary>
public sealed class AntiphonRangeDraw
{
    public required int Mode { get; init; }

    /// <summary>The real antiphon the range was drawn from.</summary>
    public required AntiphonRangeEntry Drawn { get; init; }

    /// <summary>The lowest and highest notes the made antiphon must sound: the drawn antiphon's,
    /// the lowest no higher than the final and no lower than the Profile's limit, the highest no
    /// lower than the reciting tone and no higher than the Profile's limit.</summary>
    public required int TargetLow { get; init; }
    public required int TargetHigh { get; init; }

    /// <summary>The drawn antiphon's soundings of its highest note, when the second switch is
    /// on; null otherwise.</summary>
    public int? TopBudget { get; init; }

    /// <summary>The words the antiphon's plan holds.</summary>
    public required int PlannedWords { get; init; }

    /// <summary>The drawn highest note's soundings in the words made so far in this making.</summary>
    public int TopSoFar { get; private set; }

    /// <summary>A new making begins: nothing sounded yet.</summary>
    public void StartMaking() => TopSoFar = 0;

    /// <summary>Every word made in the antiphon (the Profile's or the walker's) is counted.</summary>
    public void Count(IReadOnlyList<int>? degrees)
    {
        if (degrees is null) return;
        foreach (int d in degrees) if (d == Drawn.High) TopSoFar++;
    }

    /// <summary>Whether <paramref name="notes"/> would sound the drawn highest note more often
    /// than the drawn antiphon does; always false without the second switch.</summary>
    public bool WouldExceed(IReadOnlyList<int> notes)
    {
        if (TopBudget is not int budget) return false;
        int c = 0;
        foreach (int n in notes) if (n == Drawn.High) c++;
        return c > 0 && TopSoFar + c > budget;
    }

    /// <summary>Whether the made antiphon (its words' notes) reaches the target lowest and
    /// highest notes and, with the second switch, sounds the highest note exactly as often as
    /// the drawn antiphon.</summary>
    public bool Matches(IEnumerable<IReadOnlyList<int>> words)
    {
        var all = words.SelectMany(w => w).ToList();
        if (all.Count == 0) return false;
        if (all.Min() != TargetLow || all.Max() != TargetHigh) return false;
        return TopBudget is not int budget || all.Count(d => d == Drawn.High) == budget;
    }
}

/// <summary>The range drawn for the antiphon being made, for the duration of its making
/// (per thread; the generation of one unit runs on one thread).</summary>
public static class AntiphonRangeScope
{
    [ThreadStatic] private static AntiphonRangeDraw? _current;

    /// <summary>The draw in force, or null outside an antiphon made under the hundredth amendment.</summary>
    public static AntiphonRangeDraw? Current => _current;

    public static Scope Begin(AntiphonRangeDraw? draw) => new(draw);

    public readonly struct Scope : IDisposable
    {
        private readonly AntiphonRangeDraw? _saved;

        internal Scope(AntiphonRangeDraw? draw)
        {
            _saved = _current;
            _current = draw;
        }

        public void Dispose() => _current = _saved;
    }
}

/// <summary>
/// D294 hundredth amendment (his "1, build it" 2026-11-27): EACH ANTIPHON'S RANGE FROM A REAL
/// ANTIPHON. Before a Profile antiphon is made, one antiphon of its mode is drawn from the
/// Cantus Database folder's, among those with about as many words as the antiphon's plan (within
/// a tenth, widened until twenty antiphons are in reach); the antiphon is then made with the
/// register tables counted in the antiphons of that lowest and highest note, and made again,
/// the plan kept and new notes drawn, until it sounds those two notes (up to
/// <see cref="WordRegisterOptions.RangeMakings"/> makings, the last kept).
/// </summary>
public static class AntiphonRange
{
    /// <summary>Diagnostics (per thread, for probes and tests): antiphons drawn a range, makings
    /// made for them, and antiphons whose kept making sounded it.</summary>
    [ThreadStatic] public static int AntiphonsDrawn, MakingsMade, AntiphonsSounded;

    /// <summary>The range for an antiphon of <paramref name="plannedWords"/> words in
    /// <paramref name="mode"/>, drawn from <paramref name="tables"/>; null when the tables hold
    /// no antiphons.</summary>
    public static AntiphonRangeDraw? Draw(WordRegisterTables tables, int plannedWords, bool topAsInThatAntiphon,
        Random rng, WordRegisterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(rng);
        options ??= WordRegisterOptions.Current;
        var entries = tables.Antiphons.IsDefaultOrEmpty ? [] : tables.Antiphons;
        if (entries.Length == 0) return null;

        var pool = entries;
        double total = entries.Sum(e => e.Count);
        int band = Math.Max(1, (int)Math.Round(options.RangeWordBand * plannedWords));
        while (true)
        {
            pool = [.. entries.Where(e => Math.Abs(e.Words - plannedWords) <= band)];
            double inReach = pool.Sum(e => e.Count);
            if (inReach >= Math.Min(options.RangeMinimumAntiphons, total)) break;
            band++;
        }

        double pick = rng.NextDouble() * pool.Sum(e => e.Count);
        var drawn = pool[^1];
        foreach (var e in pool)
        {
            pick -= e.Count;
            if (pick < 0) { drawn = e; break; }
        }

        var contract = ModalContract.Get(tables.Mode);
        int bandLow = contract.AmbitusFloor;
        int bandTop = options.HighestNote(tables.Mode);
        return new AntiphonRangeDraw
        {
            Mode = tables.Mode,
            Drawn = drawn,
            TargetLow = Math.Max(bandLow, Math.Min(drawn.Low, 0)),
            TargetHigh = Math.Min(bandTop, Math.Max(drawn.High, contract.TenorDegree)),
            TopBudget = topAsInThatAntiphon ? drawn.TopSoundings : null,
            PlannedWords = plannedWords,
        };
    }
}
