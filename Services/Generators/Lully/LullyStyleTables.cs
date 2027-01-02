using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Lully;

/// <summary>The chords of one mode, named by their relation to the tonic, and how often one follows another.</summary>
public sealed class LullyHarmonyTables
{
    public List<LullyChord> Chords { get; set; } = new();
    /// <summary>How often each chord begins on a strong beat, and on a weak one.</summary>
    public List<double> OnStrong { get; set; } = new();
    public List<double> OnWeak { get; set; } = new();
    /// <summary>Rows: the chord before; columns: the chord after.</summary>
    public List<Dictionary<int, double>> Follows { get; set; } = new();
    /// <summary>The chord before a close on the tonic, and before a close on the dominant.</summary>
    public Dictionary<int, double> BeforeTonicClose { get; set; } = new();
    public Dictionary<int, double> BeforeDominantClose { get; set; } = new();
    /// <summary>Corrections to the chance of each chord, as logarithms, found by comparing generated dances with the scores.</summary>
    public Dictionary<int, double> ChordCorrection { get; set; } = new();
}

/// <summary>A key visited, by its relation to the home tonic, and how often.</summary>
public sealed record LullyKeyCount(int Tonic, bool Minor, double Count);
public sealed record LullyKeyStep(int FromTonic, bool FromMinor, int ToTonic, bool ToMinor, double Count);
public sealed record LullyCloseCount(int Tonic, bool Minor, LullyClose Close, double Count);
public sealed record LullyChordCount(LullyChord Chord, double Count);

/// <summary>What is counted by the mode of the whole piece.</summary>
public sealed class LullyModeTables
{
    public List<LullyKeyStep> KeySteps { get; set; } = new();
    public List<LullyCloseCount> FirstStrainClose { get; set; } = new();
    public List<LullyCloseCount> InnerCloseOfFirstStrain { get; set; } = new();
    public List<LullyCloseCount> InnerCloseOfLaterStrain { get; set; } = new();
    public List<LullyChordCount> FirstChord { get; set; } = new();
    public List<LullyChordCount> FirstChordOfLaterStrain { get; set; } = new();
    /// <summary>The home tonics of the pieces, on the line of fifths.</summary>
    public Dictionary<int, double> Tonics { get; set; } = new();
}

/// <summary>The places of a measure in its phrase that have tables of their own.</summary>
public enum LullyPlace { First, Middle, BeforeClose, Close, StrainClose }

/// <summary>What one kind of piece adds to the values all share, found by comparing generated pieces of the kind with Lully's: all are
/// logarithms, added to the weights and to the chances of the chords.</summary>
public sealed class LullyAdjustments
{
    /// <summary>By the place of the feature, as <see cref="LullyStyleTables.Weights"/>.</summary>
    public Dictionary<int, double> Weights { get; set; } = new();
    public Dictionary<int, double> RootMoves { get; set; } = new();
    /// <summary>By the chord's root, counted in fifths from the home tonic, in major and in minor pieces.</summary>
    public Dictionary<int, double> Major { get; set; } = new();
    public Dictionary<int, double> Minor { get; set; } = new();
    /// <summary>For chords with the root, the third, the fifth and the seventh in the bass.</summary>
    public double[] Positions { get; set; } = new double[4];
    public double Sevenths { get; set; }
    public double HomeKey { get; set; }
    public double[] RhythmLikeBefore { get; set; } = new double[4];
    [JsonIgnore] internal LullyWeights? Choices;
}

/// <summary>What is counted for one dance: its forms, and the rhythms of its measures by their place in the phrase.</summary>
public sealed class LullyDanceTables
{
    public int Beats { get; set; }
    public int BeatValue { get; set; }
    public long Upbeat { get; set; }
    /// <summary>The numbers of measures of the strains, written "8 12", and how often.</summary>
    public Dictionary<string, double> Forms { get; set; } = new();
    public Dictionary<int, double> PhraseLengths { get; set; } = new();
    /// <summary>For each place, the rhythms of the dessus in one measure and how often.</summary>
    public Dictionary<LullyPlace, Dictionary<string, double>> DessusRhythms { get; set; } = new();
    /// <summary>For each place, the units of the measure on which a new chord begins and how often.</summary>
    public Dictionary<LullyPlace, Dictionary<int, double>> ChordChanges { get; set; } = new();
    /// <summary>What the bass does while one chord lasts: by the chord's length and the move to the next bass note.</summary>
    public Dictionary<string, Dictionary<string, double>> BassFigures { get; set; } = new();
    public LullyAdjustments Adjustments { get; set; } = new();
    /// <summary>Which sixteenths of a beat all parts together strike in Lully's own pieces of the kind, and how often (<see cref="LullyBeatRhythms"/>);
    /// counted for the canarie only, empty for every other kind.</summary>
    public Dictionary<string, double> BeatRhythms { get; set; } = new();
    /// <summary>The same for the basse by itself.</summary>
    public Dictionary<string, double> BassBeatRhythms { get; set; } = new();
    private LullyBeatRhythms? _together, _ofTheBasse;
    [JsonIgnore] public LullyBeatRhythms Together => _together ??= new LullyBeatRhythms(BeatRhythms);
    [JsonIgnore] public LullyBeatRhythms OfTheBasse => _ofTheBasse ??= new LullyBeatRhythms(BassBeatRhythms);
    [JsonIgnore] public LullyMeter Meter => new(Beats, BeatValue, Upbeat);
}

/// <summary>Everything the Lully writer takes from the measurements of the scores.</summary>
public sealed class LullyStyleTables
{
    public LullyHarmonyTables Major { get; set; } = new();
    public LullyHarmonyTables Minor { get; set; } = new();
    public LullyModeTables HomeMajor { get; set; } = new();
    public LullyModeTables HomeMinor { get; set; } = new();
    public Dictionary<string, LullyDanceTables> Dances { get; set; } = new();
    /// <summary>The grounds of Lully's chaconnes and of the passacaille of Armide.</summary>
    public List<LullyGround> Grounds { get; set; } = new();
    /// <summary>Corrections to the chance of each move of the root, counted in fifths, and to the likelihood of a rhythm heard 1, 2, 4 and 8 measures before.</summary>
    public Dictionary<int, double> RootMoveCorrection { get; set; } = new();
    public double[] RhythmLikeBefore { get; set; } = { 0.25, 0.35, 0.4, 0.3 };
    /// <summary>What a chord that begins under a held note of the dessus adds to the logarithm of a rhythm's chance: by how many notes it shares
    /// with the chord before (0 to 3), first on the measure's two strongest places, then on the others. Lully holds a note through a change of
    /// chord the more often, the more notes the two chords share.</summary>
    public double[] ChordUnderANote { get; set; } = new double[8];

    /// <summary>What is added to the logarithm of the chance of a seventh chord on its root when the chord before it does not have the seventh, by
    /// the kinds of <see cref="LullySevenths"/> (ruling D608 seventh amendment).</summary>
    public double[] SeventhNotBefore { get; set; } = new double[LullySevenths.Kinds];

    /// <summary>What an inner part does during one beat, by the move to its note on the next beat.</summary>
    public Dictionary<string, Dictionary<string, double>> InnerFigures { get; set; } = new();
    /// <summary>The share of notes with a trill, by their place.</summary>
    public Dictionary<string, double> Trills { get; set; } = new();
    /// <summary>The weights of the choices, by the place of the feature; those of no effect are left out.</summary>
    public Dictionary<int, double> Weights { get; set; } = new();

    /// <summary>What sounds together on the beats of Lully's pieces (<see cref="LullySonority"/>), and how often.</summary>
    public Dictionary<string, double> Sonorities { get; set; } = new();

    /// <summary>What a sonority on a beat costs that Lully has nowhere, and one he has once or twice, as logarithms (ruling D608 eighth amendment).</summary>
    public static double SonorityNowhere { get; set; } = 4;
    public static double SonorityRare { get; set; } = 0.7;

    private Dictionary<ulong, double>? _sonorities;
    public double SonorityCost(ulong sonority)
    {
        _sonorities ??= Sonorities.ToDictionary(s => LullySonority.Read(s.Key), s => s.Value);
        return _sonorities.Count == 0 || sonority == 0 ? 0 : !_sonorities.TryGetValue(sonority, out double count) ? SonorityNowhere : count <= 2 ? SonorityRare : 0;
    }

    private LullyWeights? _weights;
    [JsonIgnore]
    public LullyWeights Choices
    {
        get
        {
            if (_weights != null) return _weights;
            var weights = new LullyWeights();
            foreach (var (place, value) in Weights) weights.Values[place] = value;
            return _weights = weights;
        }
    }

    /// <summary>The weights as they stand for one kind of piece.</summary>
    public LullyWeights ChoicesFor(LullyDanceTables dance)
    {
        var own = dance.Adjustments;
        if (own.Weights.Count == 0) return Choices;
        if (own.Choices != null) return own.Choices;
        var weights = new LullyWeights();
        Array.Copy(Choices.Values, weights.Values, weights.Values.Length);
        foreach (var (place, value) in own.Weights) weights.Values[place] += value;
        return own.Choices = weights;
    }

    public string Write() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = false });
    private static readonly Lazy<LullyStyleTables> OfTheProgram = new(() =>
    {
        using var stream = typeof(LullyStyleTables).Assembly.GetManifestResourceStream("lully-values.json")
            ?? throw new InvalidOperationException("The values of Lully's style are not in this build.");
        using var reader = new StreamReader(stream);
        return Read(reader.ReadToEnd());
    });

    /// <summary>The values the program carries, counted in Lully's scores and adjusted until generated dances agree with them.</summary>
    public static LullyStyleTables InProgram => OfTheProgram.Value;

    public static LullyStyleTables Read(string json) => JsonSerializer.Deserialize<LullyStyleTables>(json)!;
}
