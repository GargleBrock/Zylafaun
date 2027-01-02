namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// The rhythm all parts make together in one beat of a dance in six: which of the beat's six sixteenths are struck by any part. Each part is given its
/// rhythm by itself; this is what it costs to strike a place the others leave free, by how seldom Lully's own pieces of the kind strike it
/// with them. A canarie keeps its dotted beat so (ruling D608 ninth amendment). Without counts nothing costs anything.
/// </summary>
public sealed class LullyBeatRhythms
{
    public const int Places = 6;
    public const long Place = LullyNote.Quarter / 4;
    public const long Beat = Places * Place;

    /// <summary>What a beat costs that Lully has nowhere, as a logarithm: more than a part gains by it.</summary>
    public const double Nowhere = 7;

    private readonly double[]? _atLeast;     // for every set of places, the share of Lully's beats that strike all of them

    /// <param name="counted">The places struck, written "x..xx.", and how often.</param>
    public LullyBeatRhythms(IReadOnlyDictionary<string, double> counted)
    {
        if (counted.Count == 0) return;
        double all = counted.Values.Sum();
        _atLeast = new double[1 << Places];
        for (int places = 0; places < _atLeast.Length; places++)
            _atLeast[places] = counted.Where(c => (Read(c.Key) & places) == places).Sum(c => c.Value) / all;
    }

    public bool Counts => _atLeast != null;

    public static int Read(string text)
    {
        int places = 0;
        for (int i = 0; i < text.Length; i++) if (text[i] == 'x') places |= 1 << i;
        return places;
    }

    public static string Write(int places) => string.Concat(Enumerable.Range(0, Places).Select(i => (places >> i & 1) != 0 ? 'x' : '.'));

    /// <summary>The beginning of the beat a time lies in.</summary>
    public static long BeatOf(long time) => (long)Math.Floor(time / (double)Beat) * Beat;

    /// <summary>The place of a time in the beat that begins at <paramref name="beat"/>, as one bit; 0 outside the beat.</summary>
    public static int At(long time, long beat) => time < beat || time >= beat + Beat ? 0 : 1 << (int)((time - beat) / Place);

    /// <summary>The places of a beat on which a part begins a note.</summary>
    public static int Struck(IReadOnlyList<LullyNote> notes, long beat)
    {
        int low = 0, high = notes.Count;
        while (low < high) { int middle = (low + high) / 2; if (notes[middle].On < beat) low = middle + 1; else high = middle; }
        int places = 0;
        for (int i = low; i < notes.Count && notes[i].On < beat + Beat; i++) if (notes[i].Pitch is not null) places |= At(notes[i].On, beat);
        return places;
    }

    /// <summary>True where no beat of Lully's strikes all these places.</summary>
    public bool HasNot(int places) => _atLeast != null && _atLeast[places] == 0;

    /// <summary>What it costs that a beat in which <paramref name="before"/> is struck gets <paramref name="added"/> as well.</summary>
    public double Cost(int before, int added)
    {
        if (_atLeast == null || (before | added) == before) return 0;
        double now = _atLeast[before | added], then = _atLeast[before];
        // a beat already unlike any of his is made no better or worse by another note
        return now > 0 ? Math.Min(Nowhere, Math.Log(then / now)) : then > 0 ? Nowhere : 0;
    }
}
