namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// The weights of a choice: every candidate has a list of features, a feature has one weight, and the chance of a
/// candidate grows with the sum of the weights of its features. The weights are learned from Lully's scores.
/// </summary>
public sealed class LullyWeights
{
    public const int Families = 64;
    private const int FamilySize = 4096;
    public double[] Values { get; } = new double[Families * FamilySize];

    /// <summary>The place of a feature: its family and up to three small numbers, each from 0 to 15.</summary>
    public static int Feature(int family, int a, int b = 0, int c = 0) => (family * FamilySize) + (a << 8) + (b << 4) + c;

    public double Sum(ReadOnlySpan<int> features)
    {
        double sum = 0;
        foreach (int feature in features) sum += Values[feature];
        return sum;
    }
}

/// <summary>A small list of features that is filled anew for every candidate.</summary>
public ref struct LullyFeatureList
{
    private readonly Span<int> _places;
    private int _count;
    public LullyFeatureList(Span<int> places) { _places = places; _count = 0; }
    public void Add(int family, int a, int b = 0, int c = 0) => _places[_count++] = LullyWeights.Feature(family, a, b, c);
    public void Clear() => _count = 0;
    public readonly ReadOnlySpan<int> Features => _places[.._count];
}
