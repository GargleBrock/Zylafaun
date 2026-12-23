using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// A LOOK AHEAD FOR COMPLETE TRIADS (ruling C199, 2026-12-23, his "yes, build it that way in the
    /// Lassus branch"). It serves one voice or two voices that are generated after the others: the
    /// inner voices, when the outer voices stand complete.
    /// <para>For every crotchet of the piece and every pair of pitches the voices can stand on
    /// there, the table holds the least cost of going on from there to the piece's end. The cost
    /// counts the crotchets in which three or more voices sound without a complete triad. It is
    /// found by one pass from the piece's end back to its start. So a note can be weighed by
    /// where it leaves the voice, and not only by the chord it is struck in: the fault it mends
    /// is that a voice stood where no note that completes the next triad could be reached.</para>
    /// <para>THE TABLE FORBIDS NOTHING. It gives an amount to add to a note's rank; every rule of
    /// the search judges the note as before. Its own few rules only keep it from counting on
    /// moves the search would refuse: a voice holds, steps, or leaps a third, a fourth, a fifth,
    /// an octave, or a minor sixth upward; onto the bar's second or fourth crotchet it only
    /// steps; two voices that move at the same moment do not go from a fifth to a fifth or from
    /// an octave or unison to another; a move onto a dissonance is dear unless it is a passing
    /// step or makes a held note a suspension. Where a tone is planned, the voice stands on it;
    /// where a rest is planned, it is silent.</para>
    /// </summary>
    internal sealed class CompleteTriadsAheadTable
    {
        /// <summary>A note of a voice that stands before these voices are generated.</summary>
        public readonly record struct Standing(int Pitch, bool Struck, int Before, bool Passing, bool ResolvesDown, int Rank = -1);

        /// <summary>What a crotchet costs by the chord that sounds in it. A crotchet of an
        /// incomplete triad costs 1.</summary>
        public sealed record Costs
        {
            /// <summary>A sonority that fits no triad, or a triad with its fifth lowest.</summary>
            public double Dissonant { get; init; } = 0.6;
            /// <summary>The same where the candidate itself is a crotchet reached by step on the
            /// bar's second or fourth crotchet: a passing note.</summary>
            public double PassingNote { get; init; } = 0.2;
            /// <summary>A diminished triad with its third lowest.</summary>
            public double Diminished { get; init; } = 0.3;
            /// <summary>A complete triad of four or more voices in which the root is not doubled:
            /// the fifth is, or the third.</summary>
            public double FifthDoubled { get; init; } = 0.15;
            public double ThirdDoubled { get; init; } = 0.3;
            /// <summary>What a complete triad with its third lowest costs besides.</summary>
            public double ThirdLowest { get; init; } = 0.35;
            /// <summary>What a complete minor triad costs besides (ruling C200; 0 = nothing).</summary>
            public double MinorTriad { get; init; }
            /// <summary>What a crotchet costs for each voice that one of these voices is crossed
            /// with there (ruling C200; 0 = nothing).</summary>
            public double Crossed { get; init; }
            /// <summary>What it costs that the root moves from one crotchet to the next, by how
            /// many semitones it rises, 0 to 11 (ruling C200; null = not counted).</summary>
            public double[]? RootMoves { get; init; }
            /// <summary>A move: by step, a third, a fourth or fifth, wider; and what a move onto
            /// the second or fourth crotchet pays besides.</summary>
            public double Step { get; init; } = 0.10;
            public double Third { get; init; } = 0.15;
            public double Leap { get; init; } = 0.25;
            public double Wide { get; init; } = 0.9;
            public double WeakCrotchet { get; init; } = 0.15;
            /// <summary>A move onto a dissonance the search would refuse: neither a step onto
            /// the second or fourth crotchet beside a held note, nor the note that makes a
            /// held one a suspension.</summary>
            public double DissonantStrike { get; init; } = 2;
        }

        public sealed class Input
        {
            /// <summary>For each crotchet, its place in the bar, 0 to 3.</summary>
            public int[] PlaceInBar = Array.Empty<int>();
            /// <summary>For each crotchet, the standing notes that sound at its start.</summary>
            public Standing[][] StandingAt = Array.Empty<Standing[]>();
            /// <summary>One or two voices: each voice's pitches, ascending.</summary>
            public int[][] Pitches = Array.Empty<int[]>();
            /// <summary>For each voice and crotchet: <see cref="Free"/>, <see cref="Rests"/>, or
            /// the index of the one pitch planned there.</summary>
            public int[][] Planned = Array.Empty<int[]>();
            /// <summary>Each voice's place among all the voices, 0 = the highest; empty where
            /// crossing is not counted.</summary>
            public int[] Ranks = Array.Empty<int>();
            public Costs Costs = new();
        }

        public const int Free = -1, Rests = -2;
        private const double Barred = 1e6;
        /// <summary>The most crotchets ahead at which the partner's written notes are read.</summary>
        public const int PartnerReach = 10;

        private readonly Input _in;
        private readonly int _crotchets, _n0, _n1;           // _n = pitches + 1; the last index is silence
        private readonly double[][] _ahead;                    // [crotchet][i0 * _n1 + i1]: from there to the end
        private readonly double[][] _chord;                    // [crotchet][i0 * _n1 + i1]: what its chord costs
        private readonly double[][]? _crossed;                 // the same: what its crossed voices cost; null = not counted
        private readonly sbyte[][]? _root;                    // the same: the chord's root, 12 = none; null = not counted
        private readonly double[] _rootMove = new double[13 * 13]; // [root before * 13 + root]
        private readonly (int To, double Cost)[][][][] _moves; // [voice][crotchet][from]
        private readonly bool[] _clash;                       // [i0 * _n1 + i1]: the two pitches are dissonant
        private readonly Dictionary<(ulong, ulong), double> _seen = new();

        public int Voices { get; }
        public int Crotchets => _crotchets;

        private CompleteTriadsAheadTable(Input input)
        {
            _in = input;
            _crotchets = input.PlaceInBar.Length;
            Voices = input.Pitches.Length;
            _n0 = input.Pitches[0].Length + 1;
            _n1 = Voices > 1 ? input.Pitches[1].Length + 1 : 1;
            _ahead = new double[_crotchets + 1][];
            _chord = new double[_crotchets][];
            if (input.Costs.Crossed > 0 && input.Ranks.Length == Voices) _crossed = new double[_crotchets][];
            if (input.Costs.RootMoves is { Length: 12 } moves)
            {
                _root = new sbyte[_crotchets][];
                for (int a = 0; a < 12; a++)
                    for (int b = 0; b < 12; b++) _rootMove[a * 13 + b] = moves[(b - a + 12) % 12];
            }
            _moves = new (int, double)[2][][][];
            _clash = new bool[_n0 * _n1];
            if (Voices > 1)
                for (int i0 = 0; i0 < _n0 - 1; i0++)
                    for (int i1 = 0; i1 < _n1 - 1; i1++)
                        _clash[i0 * _n1 + i1] = Clash(input.Pitches[0][i0], input.Pitches[1][i1]);
        }

        public static CompleteTriadsAheadTable Build(Input input)
        {
            if (input.Pitches.Length is not (1 or 2)) throw new ArgumentException("one or two voices", nameof(input));
            var table = new CompleteTriadsAheadTable(input);
            table.ReadChords();
            for (int v = 0; v < table.Voices; v++) table.ReadMoves(v);
            table.Fill();
            return table;
        }

        /// <summary>The index of silence in a voice's list.</summary>
        public int Silence(int voice) => voice == 0 ? _n0 - 1 : _n1 - 1;

        /// <summary>The index of a pitch in the voice's list; -1 where it is not there.</summary>
        public int IndexOf(int voice, int pitch)
        {
            if (voice >= Voices) return -1;
            int at = Array.BinarySearch(_in.Pitches[voice], pitch);
            return at < 0 ? -1 : at;
        }

        /// <summary>The least cost from the crotchet to the piece's end, the voices having stood
        /// on these pitches just before it.</summary>
        public double From(int crotchet, int voice, int mine, int partner)
            => _ahead[Math.Clamp(crotchet, 0, _crotchets)][voice == 0 ? mine * _n1 + partner : partner * _n1 + mine];

        /// <summary>
        /// The least cost from <paramref name="crotchet"/> to the piece's end where the voice
        /// strikes <paramref name="pitch"/> there and holds it for <paramref name="length"/>
        /// crotchets. <paramref name="before"/> and <paramref name="partnerBefore"/>: what the two
        /// stood on just before; <paramref name="partnerNotes"/>: what the partner has written
        /// from this crotchet on, crotchet by crotchet, as far as it goes.
        /// </summary>
        public double Weigh(int crotchet, int voice, int pitch, int length, int before, int partnerBefore, ReadOnlySpan<int> partnerNotes)
        {
            int known = Math.Min(partnerNotes.Length, PartnerReach);
            length = Math.Clamp(length, 1, 15);
            ulong a = (ulong)crotchet << 24 | (ulong)(uint)voice << 23 | (ulong)(uint)pitch << 17 | (ulong)(uint)before << 11 | (ulong)(uint)partnerBefore << 5 | (uint)known;
            a |= (ulong)(uint)length << 40;
            ulong b = 0;
            for (int j = 0; j < known; j++) b = b << 6 | (uint)partnerNotes[j];
            if (_seen.TryGetValue((a, b), out double found)) return found;
            double weighed = WeighAnew(crotchet, voice, pitch, length, before, partnerBefore, partnerNotes[..known]);
            _seen[(a, b)] = weighed;
            return weighed;
        }

        private double WeighAnew(int crotchet, int voice, int pitch, int length, int before, int partnerBefore, ReadOnlySpan<int> partnerNotes)
        {
            int other = 1 - voice, partners = voice == 0 ? _n1 : _n0, mine = voice == 0 ? _n0 : _n1;
            Span<double> now = stackalloc double[Math.Max(partners, mine)], next = stackalloc double[Math.Max(partners, mine)];
            now.Fill(Barred);
            now[partnerBefore] = 0;
            int k = crotchet, end = Math.Min(_crotchets, crotchet + length);
            bool passing = length == 1 && k < _crotchets && _in.PlaceInBar[k] is 1 or 3;
            // While the note sounds: the partner goes its cheapest way beside it.
            for (; k < end; k++)
            {
                next.Fill(Barred);
                int j = k - crotchet;
                if (j < partnerNotes.Length)
                {
                    double least = Least(now[..partners]);
                    next[partnerNotes[j]] = least + ChordAt(k, voice, pitch, partnerNotes[j], passing)
                        + RootMove(k, voice, j == 0 ? before : pitch, j == 0 ? partnerBefore : partnerNotes[j - 1], pitch, partnerNotes[j]);
                }
                else if (Voices == 1) next[0] = now[0] + ChordAt(k, voice, pitch, 0, passing) + RootMove(k, voice, j == 0 ? before : pitch, 0, pitch, 0);
                else
                    for (int from = 0; from < partners; from++)
                    {
                        if (now[from] >= Barred) continue;
                        foreach (var (to, cost) in _moves[other][k][from])
                        {
                            if (j == 0 && before != pitch && Parallel(other, from, to, voice, before, pitch)) continue;
                            double total = now[from] + cost + ChordAt(k, voice, pitch, to, passing)
                                + StrikeCost(k, other, from, to, voice, j == 0 ? before : pitch, pitch)
                                + RootMove(k, voice, j == 0 ? before : pitch, from, pitch, to);
                            if (total < next[to]) next[to] = total;
                        }
                    }
                next[..partners].CopyTo(now);
            }
            if (k - crotchet >= partnerNotes.Length)
            {
                double best = Barred;
                for (int p = 0; p < partners; p++)
                    if (now[p] < Barred) best = Math.Min(best, now[p] + From(k, voice, pitch, p));
                return best;
            }
            // The partner's written notes go on past the note: now this voice goes its cheapest way beside them.
            double soFar = Least(now[..partners]);
            now.Fill(Barred);
            now[pitch] = soFar;
            int partner = partnerNotes[k - crotchet - 1];
            for (; k < _crotchets && k - crotchet < partnerNotes.Length; k++)
            {
                next.Fill(Barred);
                partner = partnerNotes[k - crotchet];
                for (int from = 0; from < mine; from++)
                {
                    if (now[from] >= Barred) continue;
                    foreach (var (to, cost) in _moves[voice][k][from])
                    {
                        double total = now[from] + cost + ChordAt(k, voice, to, partner, false)
                            + StrikeCost(k, voice, from, to, other, partnerNotes[k - crotchet - 1], partner)
                            + RootMove(k, voice, from, partnerNotes[k - crotchet - 1], to, partner);
                        if (total < next[to]) next[to] = total;
                    }
                }
                next[..mine].CopyTo(now);
            }
            double last = Barred;
            for (int m = 0; m < mine; m++)
                if (now[m] < Barred) last = Math.Min(last, now[m] + From(k, voice, m, partner));
            return last;
        }

        private static double Least(ReadOnlySpan<double> values)
        {
            double least = Barred;
            foreach (double v in values) if (v < least) least = v;
            return least;
        }

        /// <summary>What the root's move into crotchet k costs, the voice going from
        /// <paramref name="mineBefore"/> to <paramref name="mine"/> and its partner likewise.</summary>
        private double RootMove(int k, int voice, int mineBefore, int partnerBefore, int mine, int partner)
        {
            if (_root is null || k == 0) return 0;
            return voice == 0
                ? _rootMove[_root[k - 1][mineBefore * _n1 + partnerBefore] * 13 + _root[k][mine * _n1 + partner]]
                : _rootMove[_root[k - 1][partnerBefore * _n1 + mineBefore] * 13 + _root[k][partner * _n1 + mine]];
        }

        private double ChordAt(int k, int voice, int mine, int partner, bool passing)
        {
            int at = voice == 0 ? mine * _n1 + partner : partner * _n1 + mine;
            double cost = _chord[k][at];
            if (passing && cost == _in.Costs.Dissonant) cost = _in.Costs.PassingNote;
            return _crossed is null ? cost : cost + _crossed[k][at];
        }

        // ── The pass ──────────────────────────────────────────────────────────────────

        private void Fill()
        {
            int states = _n0 * _n1;
            _ahead[_crotchets] = new double[states];
            for (int k = _crotchets - 1; k >= 0; k--)
            {
                var here = _ahead[k] = new double[states];
                var after = _ahead[k + 1];
                var chord = _chord[k];
                if (_crossed is not null)
                {
                    chord = (double[])chord.Clone();
                    for (int i = 0; i < chord.Length; i++) chord[i] += _crossed[k][i];
                }
                for (int i0 = 0; i0 < _n0; i0++)
                {
                    var moves0 = _moves[0][k][i0];
                    for (int i1 = 0; i1 < _n1; i1++)
                    {
                        double best = Barred;
                        var root = _root?[k];
                        int fromRoot = root is null || k == 0 ? 12 * 13 : _root![k - 1][i0 * _n1 + i1] * 13;
                        foreach (var (to0, cost0) in moves0)
                        {
                            if (Voices == 1)
                            {
                                best = Math.Min(best, cost0 + chord[to0] + after[to0] + (root is null ? 0 : _rootMove[fromRoot + root[to0]]));
                                continue;
                            }
                            foreach (var (to1, cost1) in _moves[1][k][i1])
                            {
                                int to = to0 * _n1 + to1;
                                double total = cost0 + cost1 + chord[to] + after[to];
                                if (root is not null) total += _rootMove[fromRoot + root[to]];
                                if (_clash[to]) total += StrikeCost(k, 0, i0, to0, 1, i1, to1);
                                if (total < best && !Parallel(0, i0, to0, 1, i1, to1)) best = total;
                            }
                        }
                        here[i0 * _n1 + i1] = best;
                    }
                }
            }
        }

        /// <summary>Whether two of the voices, both moving, go from a fifth to a fifth or from
        /// an octave or unison to another.</summary>
        private bool Parallel(int voiceA, int fromA, int toA, int voiceB, int fromB, int toB)
        {
            if (fromA == toA || fromB == toB) return false;
            int[] a = _in.Pitches[voiceA], b = _in.Pitches[voiceB];
            if (fromA >= a.Length || toA >= a.Length || fromB >= b.Length || toB >= b.Length) return false;
            return Perfect(a[fromA], b[fromB]) is int was && was != 0 && was == Perfect(a[toA], b[toB]);
        }

        private static bool Clash(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;

        /// <summary>What the two voices pay where one or both move onto a dissonance with each
        /// other. Nothing where one holds and the other steps onto a weak crotchet (a passing
        /// note) or strikes on the bar's first or third (a suspension).</summary>
        private double StrikeCost(int k, int voiceA, int fromA, int toA, int voiceB, int fromB, int toB)
        {
            if (!_clash[voiceA == 0 ? toA * _n1 + toB : toB * _n1 + toA]) return 0;
            bool movesA = fromA != toA, movesB = fromB != toB;
            if (movesA == movesB) return movesA ? _in.Costs.DissonantStrike : 0;
            if (_in.PlaceInBar[k] is 0 or 2) return 0;
            int voice = movesA ? voiceA : voiceB, from = movesA ? fromA : fromB, to = movesA ? toA : toB;
            int[] pitches = _in.Pitches[voice];
            bool step = from < pitches.Length && Math.Abs(pitches[from] - pitches[to]) <= 2;
            return step ? 0 : _in.Costs.DissonantStrike;
        }

        /// <summary>The same for a move onto a dissonance with a note that already stands; a
        /// fourth above the lowest of them counts.</summary>
        private bool StrikesADissonance(int k, int pitch, bool stepOntoWeak)
        {
            int lowest = int.MaxValue;
            foreach (var s in _in.StandingAt[k]) if (!s.Passing && s.Pitch < lowest) lowest = s.Pitch;
            foreach (var s in _in.StandingAt[k])
            {
                if (s.Passing) continue;
                bool fourth = s.Pitch == lowest && pitch > lowest && (pitch - lowest) % 12 == 5;
                if (!fourth && !Clash(pitch, s.Pitch)) continue;
                if (stepOntoWeak && !s.Struck) continue;
                if (_in.PlaceInBar[k] is 0 or 2 && !s.Struck && s.ResolvesDown) continue;
                return true;
            }
            return false;
        }

        private static int Perfect(int a, int b) => (Math.Abs(a - b) % 12) switch { 0 => 1, 7 => 2, _ => 0 };

        private void ReadMoves(int voice)
        {
            var c = _in.Costs;
            int[] pitches = _in.Pitches[voice];
            int silence = pitches.Length;
            _moves[voice] = new (int, double)[_crotchets][][];
            var into = new List<(int, double)>(16);
            for (int k = 0; k < _crotchets; k++)
            {
                var row = _moves[voice][k] = new (int, double)[pitches.Length + 1][];
                int planned = _in.Planned[voice][k];
                bool weak = _in.PlaceInBar[k] is 1 or 3;
                for (int from = 0; from <= silence; from++)
                {
                    if (planned == Rests) { row[from] = new[] { (silence, 0.0) }; continue; }
                    if (planned >= 0) { row[from] = new[] { (planned, 0.0) }; continue; }
                    into.Clear();
                    for (int to = 0; to < pitches.Length; to++)
                    {
                        if (from == silence) { into.Add((to, StrikesADissonance(k, pitches[to], false) ? c.DissonantStrike : 0)); continue; }
                        int move = pitches[to] - pitches[from], size = Math.Abs(move);
                        double cost = size switch { 0 => 0, 1 or 2 => c.Step, 3 or 4 => c.Third, 5 or 7 => c.Leap, 12 => c.Wide, _ => move == 8 ? c.Wide : -1 };
                        if (cost < 0 || (weak && size > 2)) continue;
                        if (weak && size > 0) cost += c.WeakCrotchet;
                        if (size > 0)
                        {
                            bool parallel = false;
                            foreach (var s in _in.StandingAt[k])
                                if (s.Struck && s.Before >= 0 && s.Before != s.Pitch
                                    && Perfect(pitches[from], s.Before) is int was && was != 0 && was == Perfect(pitches[to], s.Pitch)) { parallel = true; break; }
                            if (parallel) continue;
                            if (StrikesADissonance(k, pitches[to], weak)) cost += c.DissonantStrike;
                        }
                        into.Add((to, cost));
                    }
                    row[from] = into.ToArray();
                }
            }
        }

        private void ReadChords()
        {
            for (int k = 0; k < _crotchets; k++)
            {
                var row = _chord[k] = new double[_n0 * _n1];
                var standing = _in.StandingAt[k];
                bool passes = false;
                foreach (var s in standing) if (s.Passing) passes = true;
                for (int i0 = 0; i0 < _n0; i0++)
                    for (int i1 = 0; i1 < _n1; i1++)
                    {
                        int p0 = i0 < _n0 - 1 ? _in.Pitches[0][i0] : -1;
                        int p1 = Voices > 1 && i1 < _n1 - 1 ? _in.Pitches[1][i1] : -1;
                        double cost = ChordCost(standing, p0, p1, passingToo: true);
                        // A passing note of a standing voice belongs to no chord.
                        if (passes) cost = Math.Min(cost, ChordCost(standing, p0, p1, passingToo: false));
                        row[i0 * _n1 + i1] = cost;
                        if (_root is not null)
                            (_root[k] ??= new sbyte[_n0 * _n1])[i0 * _n1 + i1] = cost == _in.Costs.Dissonant ? (sbyte)12 : RootOf(standing, p0, p1);
                        if (_crossed is not null)
                            (_crossed[k] ??= new double[_n0 * _n1])[i0 * _n1 + i1] = _in.Costs.Crossed * CrossedPairs(standing, p0, p1);
                    }
            }
        }

        /// <summary>The root of the pitches sounding, a passing note left out; 12 = none.</summary>
        private static sbyte RootOf(Standing[] standing, int p0, int p1)
        {
            int names = 0, lowest = int.MaxValue;
            void Add(int p) { names |= 1 << (((p % 12) + 12) % 12); if (p < lowest) lowest = p; }
            foreach (var s in standing) if (!s.Passing) Add(s.Pitch);
            if (p0 >= 0) Add(p0);
            if (p1 >= 0) Add(p1);
            int root = names == 0 ? -1 : JointVoiceSearchEngine.RootOfMask(names, ((lowest % 12) + 12) % 12);
            return root < 0 ? (sbyte)12 : (sbyte)root;
        }

        /// <summary>How many pairs of voices, one of them at least generated here, stand the wrong
        /// way round.</summary>
        private int CrossedPairs(Standing[] standing, int p0, int p1)
        {
            static bool Crossed(int rankA, int a, int rankB, int b)
                => rankA >= 0 && rankB >= 0 && a >= 0 && b >= 0 && (rankA < rankB ? a < b : rankA > rankB && a > b);
            int pairs = 0;
            foreach (var s in standing)
            {
                if (Crossed(_in.Ranks[0], p0, s.Rank, s.Pitch)) pairs++;
                if (Voices > 1 && Crossed(_in.Ranks[1], p1, s.Rank, s.Pitch)) pairs++;
            }
            if (Voices > 1 && Crossed(_in.Ranks[0], p0, _in.Ranks[1], p1)) pairs++;
            return pairs;
        }

        /// <summary>What the chord of the standing notes and the two voices' pitches (-1 =
        /// silent) costs for one crotchet.</summary>
        private double ChordCost(Standing[] standing, int p0, int p1, bool passingToo)
        {
            Span<int> count = stackalloc int[12];
            count.Clear();
            int voices = 0, names = 0, lowest = int.MaxValue;
            foreach (var s in standing) if (passingToo || !s.Passing) Add(s.Pitch, count);
            if (p0 >= 0) Add(p0, count);
            if (p1 >= 0) Add(p1, count);
            void Add(int p, Span<int> c)
            {
                int pc = ((p % 12) + 12) % 12;
                if (c[pc]++ == 0) names |= 1 << pc;
                voices++;
                if (p < lowest) lowest = p;
            }
            if (voices < 3) return 0;
            var cost = _in.Costs;
            int bass = ((lowest % 12) + 12) % 12;
            bool fitsATriad = false;
            for (int root = 0; root < 12; root++)
            {
                if ((names & (1 << root)) == 0 && System.Numerics.BitOperations.PopCount((uint)names) == 3) continue;
                for (int third = 3; third <= 4; third++)
                {
                    int t = (root + third) % 12, f = (root + 7) % 12, triad = 1 << root | 1 << t | 1 << f;
                    if ((names & ~triad) != 0) continue;
                    if (names != triad) { fitsATriad = true; continue; }
                    if (bass == f) return cost.Dissonant;
                    double low = (bass == t ? cost.ThirdLowest : 0) + (third == 3 ? cost.MinorTriad : 0);
                    if (voices < 4 || count[root] > 1) return low;
                    return low + (count[f] > 1 ? cost.FifthDoubled : cost.ThirdDoubled);
                }
                if (names == (1 << root | 1 << (root + 3) % 12 | 1 << (root + 6) % 12))
                    return bass == (root + 3) % 12 ? cost.Diminished : cost.Dissonant;
            }
            return fitsATriad ? 1 : cost.Dissonant;
        }
    }
}
