namespace Zylafaun.Services.Generators.Lully;

/// <summary>One chord of a ground: the beat it begins on (0 to 11), the chord and its key, both counted from the home tonic.</summary>
public sealed record LullyGroundChord(int Beat, LullyChord Chord, LullyKey Key);

/// <summary>The harmony of four measures as Lully has it under a couplet of a chaconne: from the tonic to the dominant, mostly over a falling bass.</summary>
public sealed record LullyGround(bool Minor, double Count, IReadOnlyList<LullyGroundChord> Chords)
{
    public const int Measures = 4;
}

/// <summary>A time in which only dessus, haute-contre and taille sound, the taille with the bass line above its place.</summary>
public readonly record struct LullyTrio(long From, long To);

/// <summary>
/// Writes a chaconne or a passacaille: couplets of four measures over a ground, each said twice, and a measure on the
/// tonic at the end. Some couplets are for three parts only.
/// </summary>
public static class LullyChaconneWriter
{
    /// <summary>The names of the two kinds, with tables of values of their own.</summary>
    public const string Chaconne = "Chaconne", Passacaille = "Passacaille";

    public static bool Writes(string kind) => kind is Chaconne or Passacaille;

    /// <summary>The numbers of measures a piece can have: two statements of four measures for each couplet, and one measure to close.</summary>
    public static readonly int[] Lengths = { 57, 81, 121, 153 };
    public static Dictionary<int[], double> Forms() => Lengths.ToDictionary(n => new[] { n }, _ => 1.0);

    /// <summary>The share of the couplets, from the fourth to the last but one, that are for three parts.</summary>
    public static double TrioShare { get; set; } = 0.25;

    public static LullyPiece Write(LullyRequest request)
    {
        var tables = request.Tables ?? throw new ArgumentException("No tables were given.", nameof(request));
        var dance = tables.Dances[request.Kind];
        var random = new Random(request.Seed);
        int tonic = request.Tonic ?? LullyDraw.From(LullyDanceWriter.TonicsOf(tables, request.Minor), random);
        int measures = request.Form is { Count: 1 } form ? form[0] : LullyDraw.From(Forms(), random)[0];
        int couplets = Math.Max(2, (measures - 1) / 8);
        var home = new LullyKey(0, request.Minor);
        var known = tables.Grounds.Where(g => g.Minor == request.Minor).ToList();

        var phrases = new List<LullyPhrase>();
        var grounds = new List<LullyGround>();
        var trios = new List<LullyTrio>();
        long measure = dance.Meter.Measure;
        bool trioBefore = false;
        for (int k = 0; k < couplets; k++)
        {
            bool last = k == couplets - 1;
            // no ground twice running; one heard before comes back a little more readily
            // the last one leads to the end of the piece
            var ground = LullyDraw.From(known.Where(g => (k == 0 || g != grounds[^1]) && (!last || g.Chords[^1].Chord.IsDominantOnItsRootIn(0)))
                .Select(g => KeyValuePair.Create(g, g.Count * (grounds.Contains(g) ? 1.4 : 1))), random);
            bool trio = k >= 3 && !last && !trioBefore && random.NextDouble() < TrioShare / (1 - TrioShare);
            trioBefore = trio;
            if (trio) trios.Add(new LullyTrio(8 * k * measure, 8 * (k + 1) * measure));
            string name = $"Couplet {k + 1}" + (trio ? ", trio" : "");
            phrases.Add(new LullyPhrase(8 * k, LullyGround.Measures, LullyClose.OnDominant, home) { Name = name });
            // the second statement is the same, or has another last measure, or a new melody on the same ground
            double again = random.NextDouble();
            phrases.Add(new LullyPhrase((8 * k) + 4, LullyGround.Measures + (last ? 1 : 0), last ? LullyClose.OnTonic : LullyClose.OnDominant, home)
            {
                Name = name + " again", OpensLike = again < 0.75 ? 2 * k : -1, MeasuresAlike = again < 0.4 ? 4 : again < 0.75 ? 3 : 0,
            });
            grounds.Add(ground); grounds.Add(ground);
        }

        LullyOuterVoices? outer = null;
        for (int attempt = 0; outer == null; attempt++)
        {
            outer = new LullyOuterVoiceWriter(tables, dance, LullyDanceWriter.PlannerFor(tables, dance, request.Minor), tonic, request.Minor, random)
                .Write(phrases, firstStrain: true, lastStrain: true, grounds: grounds);
            if (outer == null && attempt == 20) throw new InvalidOperationException("No chaconne could be made from these settings.");
        }
        var parts = new List<IReadOnlyList<LullyNote>> { outer.Dessus };
        if (request.OuterVoicesOnly) trios.Clear();
        else parts.AddRange(new LullyInnerPartWriter(tables, dance, random) { Trios = trios }.Write(outer.Line, outer.Dessus, outer.Bass));
        // in a trio the basse closes the couplet before with one beat, and is silent
        foreach (var trio in trios) LullyTheme.Clear(outer.Bass, trio.From + dance.Meter.Unit, trio.To);
        parts.Add(outer.Bass);
        var strain = new LullyStrain(dance.Meter, phrases[^1].LastMeasure + 1, outer.Line.Phrases, outer.Line.Chords, parts);
        return new LullyPiece(request.Kind, tonic, request.Minor, new[] { strain });
    }
}

/// <summary>Writes a piece of any kind there are values for.</summary>
public static class LullyPieceWriter
{
    public static LullyPiece Write(LullyRequest request) =>
        request.Kind == LullyOvertureWriter.Slow ? LullyOvertureWriter.Write(request)
        : LullyChaconneWriter.Writes(request.Kind) ? LullyChaconneWriter.Write(request)
        : LullyDanceWriter.Write(request);
}
