namespace Zylafaun.Services.Generators.Lully;

/// <summary>What the user asks for.</summary>
public sealed record LullyRequest(string Kind, bool Minor, int? Tonic, int Seed)
{
    public LullyStyleTables? Tables { get; init; }
    /// <summary>The number of measures of each strain; null = drawn.</summary>
    public IReadOnlyList<int>? Form { get; init; }
    public bool OuterVoicesOnly { get; init; }
}

/// <summary>A finished strain: its phrases, and the notes of the five parts, times counted from its first bar line.</summary>
public sealed record LullyStrain(LullyMeter Meter, int Measures, IReadOnlyList<LullyPhrase> Phrases, IReadOnlyList<LullyChordSpan> Chords, IReadOnlyList<IReadOnlyList<LullyNote>> Parts)
{
    public long End => (Measures * Meter.Measure) - Meter.Upbeat;
    /// <summary>The motive the parts take over from each other, in the fast section of an overture.</summary>
    public LullyTheme? Theme { get; init; }
}

/// <summary>A finished dance, or an overture.</summary>
public sealed record LullyPiece(string Kind, int Tonic, bool Minor, IReadOnlyList<LullyStrain> Strains);

/// <summary>Writes a whole dance: the form, the two outer voices, then the three inner parts, as Lully's workshop did.</summary>
public static class LullyDanceWriter
{
    private static readonly Dictionary<(LullyDanceTables, bool), LullyHarmonyPlanner> Planners = new();

    public static LullyHarmonyPlanner PlannerFor(LullyStyleTables tables, LullyDanceTables dance, bool minor)
    {
        lock (Planners)
        {
            if (!Planners.TryGetValue((dance, minor), out var planner)) Planners[(dance, minor)] = planner = new LullyHarmonyPlanner(tables, dance, minor);
            return planner;
        }
    }

    /// <summary>The home tonics of Lully's pieces in one mode, on the line of fifths, and how often each is found; those of one or two pieces are left out.</summary>
    public static IEnumerable<KeyValuePair<int, double>> TonicsOf(LullyStyleTables tables, bool minor)
        => (minor ? tables.HomeMinor : tables.HomeMajor).Tonics.Where(t => t.Value >= 3);

    /// <summary>Minor as often as Lully's pieces are in minor.</summary>
    public static bool DrawMinor(LullyStyleTables tables, int seed)
    {
        double minor = tables.HomeMinor.Tonics.Values.Sum(), major = tables.HomeMajor.Tonics.Values.Sum();
        return new Random(seed ^ 0x2545F491).NextDouble() < minor / (minor + major);
    }

    public static LullyPiece Write(LullyRequest request)
    {
        var tables = request.Tables ?? throw new ArgumentException("No tables were given.", nameof(request));
        var dance = tables.Dances[request.Kind];
        var random = new Random(request.Seed);
        var planner = PlannerFor(tables, dance, request.Minor);
        int tonic = request.Tonic ?? LullyDraw.From(TonicsOf(tables, request.Minor), random);
        var forms = new LullyFormPlanner(tables, dance, planner, request.Minor, random);
        var form = request.Form?.ToArray() ?? forms.DrawForm();
        var strains = new List<LullyStrain>();
        for (int s = 0; s < form.Length; s++)
        {
            bool first = s == 0, last = s == form.Length - 1;
            int measures = form[s];
            strains.Add(WriteStrain(request, dance, planner, tonic, random, () => forms.DrawPhrases(measures, first, last), first, last));
        }
        return new LullyPiece(request.Kind, tonic, request.Minor, strains);
    }

    /// <summary>Writes one strain: the outer voices over phrases that can be joined, then the inner parts.</summary>
    internal static LullyStrain WriteStrain(LullyRequest request, LullyDanceTables dance, LullyHarmonyPlanner planner, int tonic, Random random,
        Func<List<LullyPhrase>> drawPhrases, bool first, bool last, LullyEntries? entries = null)
    {
        var tables = request.Tables!;
        LullyOuterVoices? outer = null;
        for (int attempt = 0; outer == null; attempt++)
        {
            outer = new LullyOuterVoiceWriter(tables, dance, planner, tonic, request.Minor, random).Write(drawPhrases(), first, last, entries);
            if (outer == null && attempt == 20) throw new InvalidOperationException("No strain could be made from these settings.");
        }
        var parts = new List<IReadOnlyList<LullyNote>> { outer.Dessus };
        if (!request.OuterVoicesOnly) parts.AddRange(new LullyInnerPartWriter(tables, dance, random).Write(outer.Line, outer.Dessus, outer.Bass, outer.Theme));
        parts.Add(outer.Bass);
        return new LullyStrain(dance.Meter, outer.Line.Phrases[^1].LastMeasure + 1, outer.Line.Phrases, outer.Line.Chords, parts) { Theme = outer.Theme };
    }
}
