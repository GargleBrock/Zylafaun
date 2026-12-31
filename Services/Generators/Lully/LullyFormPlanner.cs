namespace Zylafaun.Services.Generators.Lully;

/// <summary>Draws the form of a dance: its strains, their phrases, and where each phrase closes.</summary>
public sealed class LullyFormPlanner
{
    private readonly LullyStyleTables _tables;
    private readonly LullyDanceTables _dance;
    private readonly LullyHarmonyPlanner _planner;
    private readonly bool _minor;
    private readonly Random _random;

    public LullyFormPlanner(LullyStyleTables tables, LullyDanceTables dance, LullyHarmonyPlanner planner, bool minor, Random random)
    {
        _tables = tables; _dance = dance; _planner = planner; _minor = minor; _random = random;
    }

    /// <summary>The numbers of measures of the strains; at most three strains, none longer than 24 measures.</summary>
    public int[] DrawForm()
    {
        var forms = FormsOf(_dance);
        return forms.Count == 0 ? new[] { 8, 12 } : LullyDraw.From(forms, _random);
    }

    /// <summary>The forms of Lully's pieces that a dance is composed in, and how often each is found.</summary>
    public static Dictionary<int[], double> FormsOf(LullyDanceTables dance) => dance.Forms
        .Select(f => (Strains: f.Key.Split(' ').Select(int.Parse).ToArray(), f.Value))
        .Where(f => f.Strains.Length is 2 or 3 && f.Strains.All(n => n is >= 4 and <= 24)).ToDictionary(f => f.Strains, f => f.Value);

    /// <summary>The phrases of one strain, their keys relative to the home tonic. <paramref name="ending"/> gives the strain's last close,
    /// <paramref name="opening"/> the number of measures of its first phrase, where they are not drawn.</summary>
    public List<LullyPhrase> DrawPhrases(int measures, bool first, bool last, LullyCloseCount? ending = null, int opening = 0)
    {
        var lengths = opening > 0 ? DrawLengths(measures - opening).Prepend(opening).ToList() : DrawLengths(measures);
        var mode = _minor ? _tables.HomeMinor : _tables.HomeMajor;
        var home = new LullyKey(0, _minor);
        var result = new List<LullyPhrase>();
        int at = 0;
        for (int p = 0; p < lengths.Count; p++)
        {
            bool ends = p == lengths.Count - 1;
            LullyCloseCount close = new(0, _minor, LullyClose.OnTonic, 1);
            if (ends && ending != null) close = ending;
            else if (!(ends && last))
            {
                var table = ends ? mode.FirstStrainClose : first ? mode.InnerCloseOfFirstStrain : mode.InnerCloseOfLaterStrain;
                var usable = table.Where(c => c.Count >= 2 && _planner.Knows(new LullyKey(c.Tonic, c.Minor))).ToList();
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    close = LullyDraw.From(usable.Select(c => KeyValuePair.Create(c, c.Count)), _random);
                    // two closes in a row do not fall on the same note, and the close before the last leaves the last its own
                    bool same = result.Count > 0 && result[^1].Key == new LullyKey(close.Tonic, close.Minor) && result[^1].Close == close.Close;
                    bool spoils = last && p == lengths.Count - 2 && close is { Tonic: 0, Close: LullyClose.OnTonic } && close.Minor == _minor;
                    if (!same && !(spoils && _random.NextDouble() < 0.7)) break;
                }
            }
            var phrase = new LullyPhrase(at, lengths[p], close.Close, new LullyKey(close.Tonic, close.Minor));
            if (p > 0 && _random.NextDouble() < OpeningsAlike) phrase = LikeAnEarlierOne(phrase, result, ends && last);
            result.Add(phrase);
            at += lengths[p];
        }
        return result;
    }

    /// <summary>The share of the later phrases of a strain that open as an earlier phrase did.</summary>
    public double OpeningsAlike { get; init; } = 0.24;

    // most often all but the last measure is taken over, or the whole phrase is said again
    private LullyPhrase LikeAnEarlierOne(LullyPhrase phrase, List<LullyPhrase> earlier, bool final)
    {
        int from = earlier.Count - 1;
        while (from > 0 && _random.NextDouble() < 0.45) from--;
        var source = earlier[from];
        double draw = _random.NextDouble();
        bool whole = draw < 0.35 && source.Measures == phrase.Measures && (!final || (source.Close == phrase.Close && source.Key == phrase.Key));
        if (whole) return phrase with { Close = source.Close, Key = source.Key, OpensLike = from, MeasuresAlike = phrase.Measures };
        int most = Math.Min(source.Measures, phrase.Measures) - 1;
        int alike = draw < 0.7 ? most : 1 + _random.Next(most);
        return phrase with { OpensLike = from, MeasuresAlike = alike };
    }

    // all ways of dividing the strain into phrases, each with the chance its lengths have in the scores
    private List<int> DrawLengths(int measures)
    {
        double all = _dance.PhraseLengths.Values.Sum();
        var chance = _dance.PhraseLengths.Where(l => l.Key is >= 3 and <= 8).ToDictionary(l => l.Key, l => l.Value / all);
        if (_dance.Upbeat > 0 && chance.ContainsKey(2)) chance[2] = 0.02;
        var ways = new double[measures + 1];
        ways[measures] = 1;
        for (int at = measures - 1; at >= 0; at--)
            foreach (var (length, share) in chance) if (at + length <= measures) ways[at] += share * ways[at + length];
        if (ways[0] <= 0) return new List<int> { measures };
        var result = new List<int>();
        for (int at = 0; at < measures;)
        {
            var next = chance.Where(l => at + l.Key <= measures && ways[at + l.Key] > 0).Select(l => KeyValuePair.Create(l.Key, l.Value * ways[at + l.Key]));
            int length = LullyDraw.From(next, _random);
            result.Add(length); at += length;
        }
        return result;
    }
}
