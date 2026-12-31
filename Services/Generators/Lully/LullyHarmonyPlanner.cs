namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// Draws the chords of a phrase from the measured successions, so that the phrase begins where the last one ended and
/// comes to its close at the right measure in the right key. The chords are drawn from all runs that can do this, each
/// with the chance the measurements give it.
/// </summary>
public sealed class LullyHarmonyPlanner
{
    private readonly record struct State(int Key, int Chord);

    private readonly LullyKey[] _keys;              // relative to the home tonic
    private readonly LullyHarmonyTables[] _tables;  // of each key
    private readonly State[] _states;
    private readonly double[][] _go;                // chance of going from one state to another, weak and strong beat not yet weighed
    private readonly double[] _strong, _weak;
    private readonly int[] _first;                  // first state of each key

    public LullyHarmonyPlanner(LullyStyleTables tables, LullyDanceTables dance, bool homeMinor)
    {
        var own = dance.Adjustments;
        var ownDegrees = homeMinor ? own.Minor : own.Major;
        var mode = homeMinor ? tables.HomeMinor : tables.HomeMajor;
        double all = mode.KeySteps.Sum(k => k.Count);
        var home = new LullyKey(0, homeMinor);
        var keys = mode.KeySteps.GroupBy(k => new LullyKey(k.ToTonic, k.ToMinor))
            .Where(g => g.Sum(k => k.Count) >= all * 0.012).OrderByDescending(g => g.Sum(k => k.Count)).Select(g => g.Key).ToList();
        if (!keys.Contains(home)) keys.Insert(0, home);
        _keys = keys.ToArray();
        _tables = _keys.Select(k => k.Minor ? tables.Minor : tables.Major).ToArray();
        _first = new int[_keys.Length];
        var states = new List<State>();
        for (int k = 0; k < _keys.Length; k++)
        {
            _first[k] = states.Count;
            for (int c = 0; c < _tables[k].Chords.Count; c++) states.Add(new State(k, c));
        }
        _states = states.ToArray();

        // the chance of going from key to key at a change of chord
        var stay = new double[_keys.Length, _keys.Length];
        for (int a = 0; a < _keys.Length; a++)
        {
            var from = mode.KeySteps.Where(s => s.FromTonic == _keys[a].Tonic && s.FromMinor == _keys[a].Minor).ToList();
            double sum = from.Sum(s => s.Count) + 1;
            for (int b = 0; b < _keys.Length; b++)
                stay[a, b] = (from.Where(s => s.ToTonic == _keys[b].Tonic && s.ToMinor == _keys[b].Minor).Sum(s => s.Count) + (a == b ? 1 : 0.02)) / sum;
        }

        _strong = new double[_states.Length];
        _weak = new double[_states.Length];
        var alone = new double[_states.Length];
        for (int k = 0; k < _keys.Length; k++)
        {
            var t = _tables[k];
            double strong = t.OnStrong.Sum(), weak = t.OnWeak.Sum(), both = strong + weak;
            for (int c = 0; c < t.Chords.Count; c++)
            {
                double share = (t.OnStrong[c] + t.OnWeak[c]) / both;
                alone[_first[k] + c] = share;
                _strong[_first[k] + c] = ((t.OnStrong[c] + (4 * share)) / (strong + 4)) / share;
                _weak[_first[k] + c] = ((t.OnWeak[c] + (4 * share)) / (weak + 4)) / share;
            }
        }

        var sevenths = _tables.Select(t => t.Chords.Select(LullySevenths.KindIn).ToArray()).ToArray();
        _go = new double[_states.Length][];
        for (int s = 0; s < _states.Length; s++)
        {
            var row = _go[s] = new double[_states.Length];
            var (key, chord) = _states[s];
            var sounding = _tables[key].Chords[chord].Transposed(_keys[key].Tonic);
            for (int k = 0; k < _keys.Length; k++)
            {
                var t = _tables[k];
                int here = t.Chords.IndexOf(sounding.Transposed(-_keys[k].Tonic));
                var follows = here < 0 ? null : t.Follows[here];
                double seen = follows?.Values.Sum() ?? 0;
                const double held = 2;     // how much the common run of chords counts beside what followed this very chord
                for (int c = 0; c < t.Chords.Count; c++)
                {
                    if (t.Chords[c].Transposed(_keys[k].Tonic) == sounding) continue;
                    double count = follows?.GetValueOrDefault(c) ?? 0;
                    double chance = here < 0 ? 0.25 * alone[_first[k] + c] : (count + (held * alone[_first[k] + c])) / (seen + held);
                    int rootMove = t.Chords[c].Root + _keys[k].Tonic - sounding.Root;
                    double adjusted = own.RootMoves.GetValueOrDefault(rootMove) + ownDegrees.GetValueOrDefault(t.Chords[c].Root + _keys[k].Tonic)
                        + own.Positions[t.Chords[c].Position] + (t.Chords[c].Size == 4 ? own.Sevenths : 0) + (_keys[k] == home ? own.HomeKey : 0);
                    if (sevenths[k][c] is >= 0 and int kind && !LullySevenths.Prepares(sounding, t.Chords[c].Transposed(_keys[k].Tonic))) adjusted += tables.SeventhNotBefore[kind];
                    row[_first[k] + c] = stay[key, k] * chance * Math.Exp(t.ChordCorrection.GetValueOrDefault(c) + tables.RootMoveCorrection.GetValueOrDefault(rootMove) + adjusted);
                }
            }
        }
    }

    /// <summary>A place where a new chord begins.</summary>
    public readonly record struct Place(long On, bool Strong, bool Close);

    /// <summary>Draws one run of chords. <paramref name="before"/> is the last chord sounded (null at the start of a strain,
    /// where <paramref name="openings"/> gives the first chord); all keys and chords are relative to the home tonic. <paramref name="fit"/>
    /// makes a chord likelier or less likely at one place. With <paramref name="endsThePiece"/> the chord before the close on the tonic is
    /// the dominant on its root, as at the end of 98 of 100 of Lully's pieces.</summary>
    public (LullyChord Chord, LullyKey Key)[]? Draw(IReadOnlyList<Place> places, (LullyChord Chord, LullyKey Key)? before,
        IReadOnlyList<LullyChordCount>? openings, LullyKey closeKey, LullyClose close, bool lastOfStrain, Random random, Func<int, LullyChord, double>? fit = null, bool endsThePiece = false)
    {
        int n = places.Count, count = _states.Length;
        int end = Array.IndexOf(_keys, closeKey);
        if (end < 0) return null;
        int closeAt = -1;
        for (int i = 0; i < n; i++) if (places[i].Close) closeAt = i;
        if (closeAt < 0) return null;
        var closing = close == LullyClose.OnTonic
            ? new LullyChord(0, closeKey.Minor ? LullyChordKind.Minor : LullyChordKind.Major, 0) : new LullyChord(1, LullyChordKind.Major, 0);
        int closingChord = _tables[end].Chords.IndexOf(closing);
        if (closingChord < 0) return null;
        int target = _first[end] + closingChord;
        var beforeClose = close == LullyClose.OnTonic ? _tables[end].BeforeTonicClose : _tables[end].BeforeDominantClose;
        if (endsThePiece && close == LullyClose.OnTonic)
        {
            var dominant = beforeClose.Where(b => _tables[end].Chords[b.Key].IsDominantOnItsRootIn(0)).ToDictionary(b => b.Key, b => b.Value);
            if (dominant.Count > 0) beforeClose = dominant;
        }
        double beforeSum = beforeClose.Values.Sum();
        double[]?[] fits = new double[n][];
        if (fit != null)
            for (int i = 0; i < n; i++)
                fits[i] = _states.Select(s => fit(i, _tables[s.Key].Chords[s.Chord].Transposed(_keys[s.Key].Tonic))).ToArray();

        // the chance, from every state at every place, of reaching the close
        var reach = new double[closeAt + 1][];
        reach[closeAt] = new double[count];
        reach[closeAt][target] = 1;
        var weighed = new double[count];
        for (int i = closeAt - 1; i >= 0; i--)
        {
            var now = reach[i] = new double[count];
            if (i == closeAt - 1)
            {
                for (int s = _first[end]; s < _first[end] + _tables[end].Chords.Count; s++)
                    now[s] = beforeClose.GetValueOrDefault(s - _first[end]) / beforeSum;
                continue;
            }
            var next = reach[i + 1];
            var weigh = places[i + 1].Strong ? _strong : _weak;
            double top = 0;
            var fitting = fits[i + 1];
            for (int q = 0; q < count; q++) weighed[q] = fitting == null ? weigh[q] * next[q] : weigh[q] * next[q] * fitting[q];
            for (int s = 0; s < count; s++)
            {
                double sum = Product(_go[s], weighed);
                now[s] = sum;
                if (sum > top) top = sum;
            }
            if (top <= 0) return null;
            for (int s = 0; s < count; s++) now[s] /= top;
        }

        var result = new (LullyChord, LullyKey)[n];
        int last = -1;
        var chance = new double[count];
        for (int i = 0; i < n; i++)
        {
            Array.Clear(chance);
            var weigh = places[i].Strong ? _strong : _weak;
            if (i == 0 && before == null)
            {
                foreach (var opening in openings!)
                    for (int k = 0; k < _keys.Length; k++)
                    {
                        int c = _tables[k].Chords.IndexOf(opening.Chord.Transposed(-_keys[k].Tonic));
                        if (c >= 0) chance[_first[k] + c] = opening.Count * (k == 0 ? 1 : k == end ? 0.4 : 0.05);
                    }
            }
            else
            {
                int from = last;
                if (i == 0)
                {
                    int key = Array.IndexOf(_keys, before!.Value.Key);
                    if (key < 0) return null;
                    int c = _tables[key].Chords.IndexOf(before.Value.Chord.Transposed(-_keys[key].Tonic));
                    if (c < 0) return null;
                    from = _first[key] + c;
                }
                for (int q = 0; q < count; q++) chance[q] = _go[from][q] * weigh[q];
            }
            if (i <= closeAt)
            {
                if (i == closeAt) { Array.Clear(chance); chance[target] = 1; }
                else for (int q = 0; q < count; q++) chance[q] *= reach[i][q];
            }
            else if (lastOfStrain) return null;
            if (fits[i] is { } here && i != closeAt) for (int q = 0; q < count; q++) chance[q] *= here[q];
            last = Pick(chance, random);
            if (last < 0) return null;
            var state = _states[last];
            result[i] = (_tables[state.Key].Chords[state.Chord].Transposed(_keys[state.Key].Tonic), _keys[state.Key]);
        }
        return result;
    }

    private static double Product(double[] a, double[] b)
    {
        var sum = System.Numerics.Vector<double>.Zero;
        int width = System.Numerics.Vector<double>.Count, i = 0;
        for (; i <= a.Length - width; i += width) sum += new System.Numerics.Vector<double>(a, i) * new System.Numerics.Vector<double>(b, i);
        double total = System.Numerics.Vector.Sum(sum);
        for (; i < a.Length; i++) total += a[i] * b[i];
        return total;
    }

    public bool Knows(LullyKey key) => Array.IndexOf(_keys, key) >= 0;

    private static int Pick(double[] chance, Random random)
    {
        double sum = 0;
        foreach (double c in chance) sum += c;
        if (sum <= 0) return -1;
        double at = random.NextDouble() * sum;
        for (int i = 0; i < chance.Length; i++) { at -= chance[i]; if (at < 0 && chance[i] > 0) return i; }
        return Array.FindLastIndex(chance, c => c > 0);
    }
}
