using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// Ruling C160 (2026-11-30, an experiment on the style value "Outer voices found together
    /// under note by note", off as shipped; his "yes, build it on its own switch and measure").
    /// A TABLE OF COMPLETABLE NOTES for one voice or for two voices written together, made
    /// before they are written: for every crotchet of the piece and every state of the voices
    /// (what each sounds, and for how many more crotchets), how few crotchets must be left
    /// without a note if the voices are continued from there to the piece's end. It is found by
    /// ONE EXHAUSTIVE PASS from the piece's end back to its start: every continuation is
    /// weighed, none is missed. The search then offers a voice only the notes that leave the
    /// fewest such crotchets (none, where the voices can be completed).
    /// <para>THE TABLE'S RULES are few, and every one of them is a rule the search has as well
    /// (so a note the table calls completable may still meet one of the search's other rules):
    /// (1) a note is struck where the writing technique allows a note of its length (the
    /// lengths by the crotchet of the bar), in a bar the voice writes note by note, and is not
    /// held into a bar it does not; (2) at its strike and for as long as it sounds it makes no
    /// second, seventh or tritone with a standing note or with the other voice's note, and no
    /// fourth with the lowest note sounding, except against a standing note struck under it
    /// that is a crotchet or shorter off the minim grid, reached and left by step as a passing
    /// note or a lower neighbour; (3) two voices that move at the same moment do not go from a
    /// fifth to a fifth or from an octave or unison to an octave or unison; (4) from its note
    /// before, a voice repeats, steps, or leaps a third, a fourth, a fifth, an octave, or a
    /// minor sixth upward; a note on the bar's second or fourth crotchet is reached by step.
    /// THE TABLE COUNTS NO DISSONANCE OF THE WRITTEN VOICES (no passing note, no suspension):
    /// it asks whether a consonant continuation exists. A candidate note itself is judged by
    /// the search alone; the table is asked only about what follows it.</para>
    /// <para>Where a voice does not write note by note (a rest, a bar with a prescribed rhythm
    /// or a pinned tone, a phrase's closing bar) the table knows nothing of it: the voice
    /// sounds nothing there for the table, and the first note after is bound to no note
    /// before.</para>
    /// </summary>
    internal sealed class CompletableNoteTable
    {
        /// <summary>The count that means "cannot be continued at all".</summary>
        public const int Cannot = 255;

        /// <summary>A note that stands before the table's voices are written: of a given voice
        /// that sounds, or of a voice written earlier.</summary>
        public readonly record struct StandingNote(long Start, long End, int Pitch);

        public sealed class Input
        {
            /// <summary>The chronon of crotchet 0, and the chronons of one crotchet.</summary>
            public long Start, Crotchet;
            /// <summary>For each crotchet, its place in its bar (0 to 3), or -1 where the
            /// crotchet lies in no whole bar.</summary>
            public int[] PlaceInBar = Array.Empty<int>();
            /// <summary>For each crotchet, whether a note may NOT be held from the crotchet
            /// before into it (a rest stands between the two bars).</summary>
            public bool[] NoHoldInto = Array.Empty<bool>();
            /// <summary>The standing voices, each sorted by start, one note at a time.</summary>
            public IReadOnlyList<IReadOnlyList<StandingNote>> Standing = Array.Empty<IReadOnlyList<StandingNote>>();
            /// <summary>One or two voices, the upper first: each voice's pitches, ascending.</summary>
            public int[][] Pitches = Array.Empty<int[]>();
            /// <summary>For each voice and crotchet, whether the voice writes note by note there.</summary>
            public bool[][] Free = Array.Empty<bool[]>();
            /// <summary>For each place in the bar (0 to 3), the lengths in crotchets a note
            /// struck there may take, ascending, none above 8.</summary>
            public int[][] LengthsByPlace = Array.Empty<int[]>();
        }

        private readonly record struct Option(int State, int Pitch, int Before, bool Struck, int Cost);
        private readonly record struct StandingNow(int Pitch, bool Struck, int Before, bool Licensed);
        private readonly record struct StandingLater(int Pitch, bool Licensed, int LowestStanding);

        private readonly Input _in;
        private readonly int _crotchets;
        private readonly int[][] _pitches = new int[2][];
        private readonly bool[][] _free = new bool[2][];
        private readonly int _s0, _s1;
        private readonly byte[][] _fewest;             // [crotchet 0..count][state0 * _s1 + state1]
        private readonly byte[][][] _longest = new byte[2][][];   // [voice][crotchet][pitch index]
        private readonly StandingNow[][] _now;
        private readonly int[] _nowLowest;
        private readonly StandingLater[][] _later;
        private readonly List<Option> _dueScratch = new(64);

        /// <summary>One or two voices.</summary>
        public int Voices { get; }

        /// <summary>How many crotchets the table covers.</summary>
        public int Crotchets => _crotchets;

        /// <summary>The fewest crotchets left without a note from the piece's start (0 = the
        /// voices can be completed).</summary>
        public int FewestFromTheStart => _fewest[0][NoneState(0) * _s1 + NoneState(1)];

        private CompletableNoteTable(Input input)
        {
            _in = input;
            _crotchets = input.PlaceInBar.Length;
            Voices = input.Pitches.Length;
            for (int v = 0; v < 2; v++)
            {
                _pitches[v] = v < Voices ? input.Pitches[v] : Array.Empty<int>();
                _free[v] = v < Voices ? input.Free[v] : new bool[_crotchets];
            }
            _s0 = (_pitches[0].Length + 1) * 8;
            _s1 = (_pitches[1].Length + 1) * 8;
            _now = new StandingNow[_crotchets][];
            _nowLowest = new int[_crotchets];
            _later = new StandingLater[_crotchets][];
            _fewest = new byte[_crotchets + 1][];
        }

        /// <summary>Makes the table. The cost grows with the product of the two voices'
        /// pitch counts; for two voices of about fourteen pitches and a piece of a hundred
        /// bars it is a second or two of one processor.</summary>
        public static CompletableNoteTable Build(Input input)
        {
            if (input.Pitches.Length is not (1 or 2)) throw new ArgumentException("one or two voices", nameof(input));
            var table = new CompletableNoteTable(input);
            table.ReadStanding();
            table.FindLongest();
            table.Fill();
            return table;
        }

        // ── What the engine asks ──────────────────────────────────────────────────────

        /// <summary>The crotchet that begins at <paramref name="chronon"/>, or -1.</summary>
        public int CrotchetAt(long chronon)
        {
            long into = chronon - _in.Start;
            if (into < 0 || into % _in.Crotchet != 0) return -1;
            long k = into / _in.Crotchet;
            return k < _crotchets ? (int)k : -1;
        }

        /// <summary>Whether the voice writes note by note at the crotchet, for the table.</summary>
        public bool IsFree(int voice, int crotchet)
            => voice < Voices && crotchet >= 0 && crotchet < _crotchets && _free[voice][crotchet];

        /// <summary>The state "no note sounds, and the next note is bound to none before".</summary>
        public int NoneState(int voice) => _pitches[voice].Length * 8;

        /// <summary>The state of a voice that sounds <paramref name="pitch"/> for
        /// <paramref name="crotchetsStillToSound"/> more crotchets (0 = its note has just
        /// ended); -1 where the table does not hold the pitch or the length.</summary>
        public int StateOf(int voice, int pitch, int crotchetsStillToSound)
        {
            if (crotchetsStillToSound < 0 || crotchetsStillToSound > 7) return -1;
            int index = Array.BinarySearch(_pitches[voice], pitch);
            return index < 0 ? -1 : index * 8 + crotchetsStillToSound;
        }

        /// <summary>The fewest crotchets left without a note when the voices stand in these
        /// states at the START of <paramref name="crotchet"/> (the piece's end included);
        /// <see cref="Cannot"/> where no continuation exists.</summary>
        public int FewestFrom(int crotchet, int voice, int stateOfVoice, int stateOfOther)
        {
            if (crotchet < 0 || crotchet > _crotchets || stateOfVoice < 0 || stateOfOther < 0) return Cannot;
            int state0 = voice == 0 ? stateOfVoice : stateOfOther, state1 = voice == 0 ? stateOfOther : stateOfVoice;
            return _fewest[crotchet][state0 * _s1 + state1];
        }

        /// <summary>The same where the other voice is due to strike at <paramref name="crotchet"/>
        /// and has not chosen: the best over what it may do there (its note before
        /// <paramref name="otherPitchBefore"/>, -1 = none), the candidate's voice standing
        /// in <paramref name="stateOfVoiceAfter"/> after that crotchet. What the other voice
        /// strikes is not judged against the candidate here; the search judges it.</summary>
        public int FewestFromWithOtherDue(int crotchet, int voice, int stateOfVoiceAfter, int otherPitchBefore)
        {
            if (crotchet < 0 || crotchet >= _crotchets || stateOfVoiceAfter < 0) return Cannot;
            int other = 1 - voice;
            int before = otherPitchBefore >= 0 ? StateOf(other, otherPitchBefore, 0) : NoneState(other);
            if (before < 0) before = NoneState(other);
            var options = _dueScratch;
            OptionsFor(other, crotchet, before, options);
            int best = Cannot;
            foreach (var o in options)
            {
                int next = FewestFrom(crotchet + 1, voice, stateOfVoiceAfter, o.State);
                if (next != Cannot && o.Cost + next < best) best = o.Cost + next;
            }
            return best;
        }

        /// <summary>For the measuring program: the notes the table itself lets the voice strike
        /// at the crotchet (its note before <paramref name="pitchBefore"/>, -1 = none; the
        /// other voice in <paramref name="otherState"/> at the crotchet's start), each with
        /// its length in crotchets and the fewest crotchets it leaves without a note.</summary>
        public void NotesTheTableAllows(int crotchet, int voice, int pitchBefore, int otherState,
            List<(int Pitch, int Crotchets, int Fewest)> into)
        {
            into.Clear();
            if (crotchet < 0 || crotchet >= _crotchets || otherState < 0) return;
            int mine = pitchBefore >= 0 ? StateOf(voice, pitchBefore, 0) : NoneState(voice);
            if (mine < 0) mine = NoneState(voice);
            var own = new List<Option>(64);
            var others = new List<Option>(64);
            OptionsFor(voice, crotchet, mine, own);
            OptionsFor(1 - voice, crotchet, otherState, others);
            foreach (var o in own)
            {
                if (!o.Struck) continue;
                int best = Cannot;
                foreach (var p in others)
                {
                    var (o0, o1) = voice == 0 ? (o, p) : (p, o);
                    int next = _fewest[crotchet + 1][o0.State * _s1 + o1.State];
                    if (next == Cannot || !MaySoundTogether(crotchet, o0, o1)) continue;
                    best = Math.Min(best, o.Cost + p.Cost + next);
                }
                if (best != Cannot) into.Add((o.Pitch, o.State % 8 + 1, best));
            }
        }

        /// <summary>The crotchets, with the voice, where the best continuation from the
        /// piece's start leaves a voice without a note: the places where the voices cannot
        /// be completed under the table's rules. Empty where they can.</summary>
        public IReadOnlyList<(int Crotchet, int Voice)> PlacesWithoutANote()
        {
            var places = new List<(int, int)>();
            int state0 = NoneState(0), state1 = NoneState(1);
            if (_fewest[0][state0 * _s1 + state1] is 0 or Cannot) return places;
            var options0 = new List<Option>(64);
            var options1 = new List<Option>(64);
            for (int k = 0; k < _crotchets; k++)
            {
                int want = _fewest[k][state0 * _s1 + state1];
                OptionsFor(0, k, state0, options0);
                OptionsFor(1, k, state1, options1);
                bool found = false;
                foreach (var o0 in options0)
                {
                    foreach (var o1 in options1)
                    {
                        int next = _fewest[k + 1][o0.State * _s1 + o1.State];
                        if (next == Cannot || o0.Cost + o1.Cost + next != want || !MaySoundTogether(k, o0, o1)) continue;
                        if (o0.Cost > 0) places.Add((k, 0));
                        if (o1.Cost > 0) places.Add((k, 1));
                        state0 = o0.State; state1 = o1.State;
                        found = true;
                        break;
                    }
                    if (found) break;
                }
                if (!found) break;
            }
            return places;
        }

        // ── The pass ──────────────────────────────────────────────────────────────────

        private static int Pc(int v) => ((v % 12) + 12) % 12;
        private static bool Clash(int a, int b) => Pc(a - b) is 1 or 2 or 6 or 10 or 11;
        private static bool Dissonant(int a, int b, int lowest)
            => Clash(a, b) || ((Math.Max(a, b) - Math.Min(a, b)) % 12 == 5 && Math.Min(a, b) == lowest);
        /// <summary>1 = an octave or unison, 2 = a fifth, 0 = neither.</summary>
        private static int Perfect(int a, int b)
        {
            int d = (Math.Max(a, b) - Math.Min(a, b)) % 12;
            return d == 0 ? 1 : d == 7 ? 2 : 0;
        }
        private static bool LineMoveAllowed(int from, int to)
            => Math.Abs(to - from) is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 12 || to - from == 8;
        private static bool IsStep(int from, int to) => Math.Abs(to - from) is 1 or 2;

        private static int IndexAt(IReadOnlyList<StandingNote> notes, long chronon)
        {
            int lo = 0, hi = notes.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                var n = notes[mid];
                if (chronon < n.Start) hi = mid - 1;
                else if (chronon >= n.End) lo = mid + 1;
                else return mid;
            }
            return -1;
        }

        private static int FirstFrom(IReadOnlyList<StandingNote> notes, long chronon)
        {
            int lo = 0, hi = notes.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (notes[mid].Start < chronon) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        /// <summary>The licence of a standing note struck dissonant under a held note: a
        /// crotchet or shorter, off the minim grid, reached from the note before and left to
        /// the note after with no rest between, both by step, as a passing note or a lower
        /// neighbour.</summary>
        private bool Licensed(IReadOnlyList<StandingNote> notes, int i)
        {
            var n = notes[i];
            if (n.End - n.Start > _in.Crotchet || (n.Start - _in.Start) % (2 * _in.Crotchet) == 0) return false;
            if (i == 0 || notes[i - 1].End != n.Start) return false;
            if (i + 1 >= notes.Count || notes[i + 1].Start != n.End) return false;
            int entry = n.Pitch - notes[i - 1].Pitch, exit = notes[i + 1].Pitch - n.Pitch;
            if (Math.Abs(entry) is not (1 or 2) || Math.Abs(exit) is not (1 or 2)) return false;
            return Math.Sign(entry) == Math.Sign(exit) || (entry < 0 && exit > 0);
        }

        /// <summary>For every crotchet: the standing notes that sound at its start, the lowest
        /// of them, and the standing notes struck later within it.</summary>
        private void ReadStanding()
        {
            var now = new List<StandingNow>();
            var later = new List<StandingLater>();
            for (int k = 0; k < _crotchets; k++)
            {
                long tick = _in.Start + k * _in.Crotchet;
                now.Clear(); later.Clear();
                int lowest = int.MaxValue;
                foreach (var voice in _in.Standing)
                {
                    int at = IndexAt(voice, tick);
                    if (at >= 0)
                    {
                        bool struck = voice[at].Start == tick;
                        int before = struck && at > 0 && voice[at - 1].End == tick ? voice[at - 1].Pitch : -1;
                        now.Add(new StandingNow(voice[at].Pitch, struck, before, struck && Licensed(voice, at)));
                        lowest = Math.Min(lowest, voice[at].Pitch);
                    }
                    for (int j = at >= 0 ? at + 1 : FirstFrom(voice, tick); j < voice.Count && voice[j].Start < tick + _in.Crotchet; j++)
                    {
                        if (voice[j].Start <= tick) continue;
                        int lowestThen = int.MaxValue;
                        foreach (var other in _in.Standing)
                        {
                            int o = IndexAt(other, voice[j].Start);
                            if (o >= 0) lowestThen = Math.Min(lowestThen, other[o].Pitch);
                        }
                        later.Add(new StandingLater(voice[j].Pitch, Licensed(voice, j), lowestThen));
                    }
                }
                _now[k] = now.ToArray();
                _nowLowest[k] = lowest;
                _later[k] = later.ToArray();
            }
        }

        /// <summary>For every voice, crotchet and pitch: the most crotchets a note struck
        /// there may last, by the bars the voice writes note by note and by seconds, sevenths
        /// and tritones against the standing notes alone (a fourth is judged where the lowest
        /// note is known).</summary>
        private void FindLongest()
        {
            for (int v = 0; v < 2; v++)
            {
                var pitches = _pitches[v];
                _longest[v] = new byte[_crotchets][];
                for (int k = 0; k < _crotchets; k++)
                {
                    var row = _longest[v][k] = new byte[pitches.Length];
                    if (!_free[v][k] || _in.PlaceInBar[k] < 0) continue;
                    // How far the voice may hold a note from here at all.
                    int span = 1;
                    while (span < 8 && k + span < _crotchets && _free[v][k + span] && !_in.NoHoldInto[k + span]) span++;
                    for (int q = 0; q < pitches.Length; q++)
                    {
                        int most = span, pitch = pitches[q];
                        foreach (var standing in _now[k])
                            if (Clash(pitch, standing.Pitch)) { most = 0; break; }
                        for (int u = 0; u < most; u++)
                        {
                            bool clash = false;
                            if (u > 0)
                                foreach (var standing in _now[k + u])
                                    if (standing.Struck && !standing.Licensed && Clash(pitch, standing.Pitch)) { clash = true; break; }
                            if (clash) { most = u; break; }
                            foreach (var standing in _later[k + u])
                                if (!standing.Licensed && Clash(pitch, standing.Pitch)) { clash = true; break; }
                            // A clash struck inside this crotchet: the note cannot sound
                            // through it, so it must have ended before the crotchet.
                            if (clash) { most = u; break; }
                        }
                        row[q] = (byte)most;
                    }
                }
            }
        }

        /// <summary>What a voice in <paramref name="state"/> may do in the crotchet.</summary>
        private void OptionsFor(int voice, int crotchet, int state, List<Option> options)
        {
            options.Clear();
            var pitches = _pitches[voice];
            int none = pitches.Length, p = state / 8, r = state % 8;
            if (p == none && r > 0) return;
            if (!_free[voice][crotchet])
            {
                // Not written note by note here: the table knows nothing of the voice.
                if (r == 0) options.Add(new Option(none * 8, -1, -1, false, 0));
                return;
            }
            if (r > 0)
            {
                if (!_in.NoHoldInto[crotchet]) options.Add(new Option(p * 8 + r - 1, pitches[p], -1, false, 0));
                return;
            }
            options.Add(new Option(none * 8, -1, -1, false, 1));
            int place = _in.PlaceInBar[crotchet];
            if (place < 0) return;
            bool weakCrotchet = place is 1 or 3;
            if (weakCrotchet && p == none) return;
            int[] lengths = _in.LengthsByPlace[place];
            var longest = _longest[voice][crotchet];
            for (int q = 0; q < pitches.Length; q++)
            {
                if (longest[q] == 0) continue;
                if (p != none && (!LineMoveAllowed(pitches[p], pitches[q]) || (weakCrotchet && !IsStep(pitches[p], pitches[q])))) continue;
                foreach (int length in lengths)
                {
                    if (length > longest[q]) break;
                    options.Add(new Option(q * 8 + length - 1, pitches[q], p != none ? pitches[p] : -1, true, 0));
                }
            }
        }

        /// <summary>Whether the two voices' options may stand in one crotchet: against each
        /// other and against the standing notes, at the crotchet's start and at each standing
        /// note struck later within it. A pair of notes is judged where one of the two is
        /// struck.</summary>
        private bool MaySoundTogether(int crotchet, Option o0, Option o1)
        {
            int p0 = o0.Pitch, p1 = o1.Pitch;
            int lowest = _nowLowest[crotchet];
            if (p0 >= 0 && p0 < lowest) lowest = p0;
            if (p1 >= 0 && p1 < lowest) lowest = p1;
            if (p0 >= 0 && p1 >= 0 && (o0.Struck || o1.Struck))
            {
                if (Dissonant(p0, p1, lowest)) return false;
                if (o0.Struck && o1.Struck && o0.Before >= 0 && o1.Before >= 0 && o0.Before != p0 && o1.Before != p1)
                {
                    int before = Perfect(o0.Before, o1.Before);
                    if (before != 0 && before == Perfect(p0, p1)) return false;
                }
            }
            foreach (var standing in _now[crotchet])
            {
                if (!WithAStandingNote(o0, standing, lowest)) return false;
                if (!WithAStandingNote(o1, standing, lowest)) return false;
            }
            foreach (var standing in _later[crotchet])
            {
                if (standing.Licensed) continue;
                int low = standing.LowestStanding;
                if (p0 >= 0 && p0 < low) low = p0;
                if (p1 >= 0 && p1 < low) low = p1;
                if (p0 >= 0 && Dissonant(p0, standing.Pitch, low)) return false;
                if (p1 >= 0 && Dissonant(p1, standing.Pitch, low)) return false;
            }
            return true;
        }

        private static bool WithAStandingNote(Option o, StandingNow standing, int lowest)
        {
            if (o.Pitch < 0 || !(o.Struck || standing.Struck)) return true;
            if (Dissonant(o.Pitch, standing.Pitch, lowest) && !(standing.Struck && !o.Struck && standing.Licensed)) return false;
            if (o.Struck && standing.Struck && o.Before >= 0 && standing.Before >= 0
                && o.Before != o.Pitch && standing.Before != standing.Pitch)
            {
                int before = Perfect(o.Before, standing.Before);
                if (before != 0 && before == Perfect(o.Pitch, standing.Pitch)) return false;
            }
            return true;
        }

        /// <summary>The pass from the piece's end back to its start.</summary>
        private void Fill()
        {
            int states = _s0 * _s1;
            var end = _fewest[_crotchets] = new byte[states];
            Array.Fill(end, (byte)Cannot);
            for (int a = 0; a < _s0; a += 8)
                for (int b = 0; b < _s1; b += 8)
                    end[a * _s1 + b] = 0;   // both voices' notes end with the piece

            var options0 = new List<Option>[_s0];
            var options1 = new List<Option>[_s1];
            for (int a = 0; a < _s0; a++) options0[a] = new List<Option>();
            for (int b = 0; b < _s1; b++) options1[b] = new List<Option>();

            for (int k = _crotchets - 1; k >= 0; k--)
            {
                for (int a = 0; a < _s0; a++) OptionsFor(0, k, a, options0[a]);
                for (int b = 0; b < _s1; b++) OptionsFor(1, k, b, options1[b]);
                var here = _fewest[k] = new byte[states];
                var next = _fewest[k + 1];
                for (int a = 0; a < _s0; a++)
                {
                    var list0 = options0[a];
                    for (int b = 0; b < _s1; b++)
                    {
                        int best = Cannot;
                        var list1 = options1[b];
                        if (list0.Count > 0 && list1.Count > 0)
                        {
                            foreach (var o0 in list0)
                            {
                                if (o0.Cost >= best) continue;
                                int row = o0.State * _s1;
                                foreach (var o1 in list1)
                                {
                                    int after = next[row + o1.State];
                                    if (after == Cannot) continue;
                                    int cost = o0.Cost + o1.Cost + after;
                                    if (cost >= best || !MaySoundTogether(k, o0, o1)) continue;
                                    best = cost;
                                    if (best == 0) break;
                                }
                                if (best == 0) break;
                            }
                        }
                        here[a * _s1 + b] = (byte)Math.Min(best, Cannot);
                    }
                }
            }
        }
    }
}
