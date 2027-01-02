using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C203 first amendment (2026-12-25, his "it's extremely important that we match
    // Palestrina's rate of phrases that open with imitations"): the pitch a planned
    // statement of the soggetto begins on is settled when its voice is generated.
    //
    // The planner lays a point's statements against one another before a note of the piece
    // stands. When a voice's turn comes the voices generated before it are written, and a
    // statement could stand against a note of theirs that it cannot sing; it was then given
    // up, and the voice entered without the soggetto. Now each statement carries its other
    // pitches (ImitationEntry.OtherPitches, the same soggetto begun on another note, in the order
    // of the style's answering intervals). Before a voice's phase begins, each of its statements
    // is read against everything that stands beside it: the voices generated, the given voices,
    // the statements and cadence notes still planned for the others; it is laid on the pitch
    // that fits best. When the search comes to its first note, its pitches are that decision's
    // candidates, in the order in which they fit, so the search changes the statement's pitch
    // as it changes any other note's.
    //
    // The places of its notes never change, so the bars' rhythms stand as planned.
    // ─────────────────────────────────────────────────────────────────────────
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>One planned statement that may be moved: its place in the request's plans, its
        /// notes' columns and times, and the pitches it may take (the planned ones first).</summary>
        private sealed class MovableStatement
        {
            public int Point, Entry, Slot;
            public int[] Cols = Array.Empty<int>();
            public long[] Starts = Array.Empty<long>(), Ends = Array.Empty<long>();
            public int[][] Pitches = Array.Empty<int[]>();
            public int At;
            public int[] Now => Pitches[At];
            /// <summary>Which of its pitches begins on this one; -1 = none.</summary>
            public int BeginningOn(int pitch) => Array.FindIndex(Pitches, p => p[0] == pitch);
        }

        private List<MovableStatement>? _movable;

        /// <summary>Reads the statements that carry other pitches, once their notes have been laid on
        /// the columns. A statement with a note the cadence owns, or one in a bar whose rhythm is
        /// not prescribed, stays as planned.</summary>
        private void PrepareMovableStatements()
        {
            _movable = null;
            if (_req.ImitationPlans is not { Count: > 0 } points) return;
            for (int p = 0; p < points.Count; p++)
                for (int e = 0; e < points[p].Entries.Count; e++)
                {
                    var entry = points[p].Entries[e];
                    if (entry.OtherPitches is not { Count: > 0 } others || entry.BreathTones.Count > 0) continue;
                    if (entry.Slot < 0 || entry.Slot >= _req.FreeSlots.Count || !_dyn[entry.Slot]) continue;
                    int n = entry.Pins.Count;
                    var s = new MovableStatement
                    {
                        Point = p, Entry = e, Slot = entry.Slot,
                        Cols = new int[n], Starts = new long[n], Ends = new long[n],
                        Pitches = others.Where(o => o.Length == n).Prepend(entry.Pins.Select(pin => pin.Pitch).ToArray()).ToArray(),
                    };
                    s.Pitches = s.Pitches.DistinctBy(p => p.Length > 0 ? p[0] : 0).ToArray();
                    bool whole = n > 0;
                    for (int i = 0; i < n && whole; i++)
                    {
                        var pin = entry.Pins[i];
                        int g = pin.GivenIndex;
                        whole = g >= 0 && g < _givenCount && !_givenRemoved[s.Slot][g] && _figureForced[s.Slot][g];
                        if (!whole) break;
                        var attacks = _figureTable[g][(int)_figureOf[s.Slot][g]!.Value];
                        int at = attacks is null ? -1 : pin.AttackOrdinal < 0 ? attacks.Length - 1 : pin.AttackOrdinal;
                        whole = attacks is not null && at >= 0 && at < attacks.Length;
                        if (!whole) break;
                        int col = attacks![at].Col;
                        s.Cols[i] = col;
                        s.Starts[i] = _columns[col].Start;
                        s.Ends[i] = at + 1 < attacks.Length ? _columns[attacks[at + 1].Col].Start : _givenEnd[g];
                        whole = _pinnedPitch[s.Slot][col] is null && _imitationPinnedPitch[s.Slot][col] == pin.Pitch
                            && (i == 0 || s.Starts[i] > s.Starts[i - 1]);
                    }
                    // The music kept from before stands as it is.
                    if (whole && _req.Kept is { } kept && kept.BeforeGivenIndex > 0
                        && entry.Pins.Min(pin => pin.GivenIndex) < kept.BeforeGivenIndex) whole = false;
                    if (whole && s.Pitches.Length > 1) (_movable ??= new()).Add(s);
                }
            _movable?.Sort((a, b) => a.Starts[0].CompareTo(b.Starts[0]));
        }

        /// <summary>A fresh attempt: every statement on its planned pitch again.</summary>
        private void StatementsAsPlanned()
        {
            HeightsAsPlanned();
            if (_movable is null) return;
            RhythmsAsPlanned();
            foreach (var s in _movable) PutOn(s, 0);
        }

        private bool GivenUp(MovableStatement s)
        {
            foreach (int col in s.Cols)
                if (_entryAbandoned[s.Slot][EntryKeyAt(s.Slot, col)]) return true;
            return false;
        }

        /// <summary>Lays the statement on another of its pitches: the notes its voice is to sing, and
        /// the times the other voices keep clear of.</summary>
        private void PutOn(MovableStatement s, int at)
        {
            if (at == s.At) return;
            var before = s.Now;
            s.At = at;
            var spans = _futurePinSpans[s.Slot];
            for (int i = 0; i < s.Cols.Length; i++)
            {
                _imitationPinnedPitch[s.Slot][s.Cols[i]] = s.Now[i];
                for (int k = 0; k < spans.Length; k++)
                    if (spans[k].Pitch == before[i] && spans[k].Start <= s.Starts[i] && spans[k].End > s.Starts[i])
                    { spans[k].Pitch = s.Now[i]; break; }
            }
        }

        /// <summary>Before a phase begins: each statement of its voices that clashes with what stands
        /// beside it is moved to the pitch that clashes least.</summary>
        private void FitStatementsOf(List<int> phaseVoices, int fromColumn = 0)
        {
            if (_movable is null) return;
            foreach (var s in _movable)
                if (phaseVoices.Contains(s.Slot) && s.Cols[0] >= fromColumn && s.Cols[0] < _windowStop && !GivenUp(s)) PutOn(s, PitchesInTurn(s, NotesBeside(null, s))[0].At);
        }

        /// <summary>The statement's pitches from the one that fits best to the one that fits least:
        /// what clashes with the notes beside it, then a distance from the statements of the same soggetto
        /// before and after it that is no fourth, fifth or octave, then the planner's own order.</summary>
        private List<(int At, double Cost)> PitchesInTurn(MovableStatement s, List<BesideVoice> beside)
        {
            var turn = new List<(int At, double Cost)>(s.Pitches.Length);
            var (before, after) = StatementsBesideInTime(s);
            for (int k = 0; k < s.Pitches.Length; k++)
            {
                double cost = ClashesOf(s, s.Pitches[k], beside) + 0.02 * k;
                if (BeginsOnAnotherDegree(s.Slot, s.Cols[0], s.Pitches[k][0])) cost += OtherFirstNoteCost;
                if (before is not null && Math.Abs(s.Pitches[k][0] - before.Now[0]) % 12 is not (0 or 5 or 7)) cost += OtherIntervalCost;
                if (after is not null && Math.Abs(s.Pitches[k][0] - after.Now[0]) % 12 is not (0 or 5 or 7)) cost += OtherIntervalCost;
                int phrase = _columns[s.Cols[0]].Phrase, highest = s.Pitches[k].Max();
                if (highest > HeightOf(s.Slot, phrase)) cost += AboveThePlannedHeightCost;
                else if (highest < HeightOf(s.Slot, phrase) && ReachesItsHighestNote(s.Slot, phrase)) cost += ShortOfTheHighestNoteCost;
                if (_heights?[s.Slot] is not null && BeginsOnItsHighPoint(phrase) && s.Pitches[k][0] < HeightOf(s.Slot, phrase)
                    && !ContiguousWithPrev(s.Slot, s.Cols[0])) cost += BeginsShortOfItsHighPointCost;
                turn.Add((k, cost));
            }
            turn.Sort((a, b) => a.Cost != b.Cost ? a.Cost.CompareTo(b.Cost) : a.At.CompareTo(b.At));
            return turn;
        }

        /// <summary>What a distance other than a fourth, a fifth or an octave from a neighbouring entry
        /// weighs against a clash (1): less in a style with more of them (ruling C204 nineteenth amendment;
        /// 1.2 at Palestrina's share, 0.65 at Gesualdo's).</summary>
        private double OtherIntervalCost => 1.2 * Math.Clamp((1 - _req.StatementsAtOtherIntervalsShare) / 0.85, 0, 1);

        /// <summary>What a statement that goes above its phrase's planned height (ruling C207) weighs
        /// against a clash (1).</summary>
        internal static double AboveThePlannedHeightCost = 0.8;

        /// <summary>What a statement that stops short of the voice's highest note weighs against a clash
        /// (1), in a phrase planned to reach that note (ruling C207).</summary>
        internal static double ShortOfTheHighestNoteCost = 0.6;

        /// <summary>What a statement that begins lower than its phrase's height weighs against a clash (1),
        /// in a phrase that is to begin on its high point.</summary>
        internal static double BeginsShortOfItsHighPointCost = 0.6;

        /// <summary>The style's share of the statements may begin at another interval than a fourth, a fifth
        /// or an octave from the statement before; the others wait for one of those.</summary>
        private bool MayStandAtAnyInterval(MovableStatement s)
            => _atAnyInterval.Contains((s.Slot, EntryKeyAt(s.Slot, s.Cols[0])))
                || Cadences.LineEndingClosePlanner.Roll(_req.Seed, s.Cols[0], s.Slot, 0x203D) < _req.StatementsAtOtherIntervalsShare;

        /// <summary>Whether the pitch is a fourth, a fifth or an octave from the statement before it, and
        /// from the one after it where that one is written.</summary>
        private bool AnswersAtAPerfectInterval(MovableStatement s, int pitch)
        {
            var (before, after) = StatementsBesideInTime(s);
            return (before is null || Math.Abs(pitch - before.Now[0]) % 12 is 0 or 5 or 7)
                && (after is null || _committed[after.Slot] is null || Math.Abs(pitch - after.Now[0]) % 12 is 0 or 5 or 7);
        }

        /// <summary>The statements of the same soggetto next before and next after this one, eight breves
        /// away at the most.</summary>
        private (MovableStatement? Before, MovableStatement? After) StatementsBesideInTime(MovableStatement s)
        {
            long most = 16 * (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            (MovableStatement? Before, MovableStatement? After) = (null, null);
            foreach (var m in _movable!)   // in the order of time
            {
                if (ReferenceEquals(m, s) || GivenUp(m) || Math.Abs(m.Starts[0] - s.Starts[0]) > most || !SameSoggetto(m, s)) continue;
                if (m.Starts[0] <= s.Starts[0]) Before = m;
                else { After = m; break; }
            }
            return (Before, After);
        }

        /// <summary>Whether two statements begin alike to the ear: four intervals in the same directions, each
        /// within a semitone (the reading of the corpus measurements).</summary>
        private static bool SameSoggetto(MovableStatement a, MovableStatement b)
        {
            int n = Math.Min(4, Math.Min(a.Now.Length, b.Now.Length) - 1);
            for (int i = 1; i <= n; i++)
            {
                int x = a.Now[i] - a.Now[i - 1], y = b.Now[i] - b.Now[i - 1];
                if (Math.Sign(x) != Math.Sign(y) || Math.Abs(Math.Abs(x) - Math.Abs(y)) > 1) return false;
            }
            return n > 0;
        }

        /// <summary>The statement whose first note this place is, where its pitch is the search's
        /// choice; null elsewhere.</summary>
        private MovableStatement? StatementBeginningAt(int slot, int col)
        {
            if (_movable is null || _imitationPinnedPitch[slot][col] is null) return null;
            foreach (var s in _movable)
                if (s.Slot == slot && s.Cols[0] == col) return s;
            return null;
        }

        /// <summary>Which note of a statement that may be moved is planned there, from 0; -1 = none.</summary>
        private int NoteOfAStatement(int slot, int col)
        {
            if (_movable is not null)
                foreach (var s in _movable)
                    if (s.Slot == slot && Array.IndexOf(s.Cols, col) is >= 0 and int note) return note;
            return -1;
        }

        /// <summary>The voices of all groups go back before the column <paramref name="first"/>: the
        /// statements that begin after it leave the pitches they failed on. In turn they stand as
        /// planned, where they fit one another, and each on one of the pitches that fit what stands
        /// beside it, drawn anew.</summary>
        private void LayStatementsAnew(int first, bool asPlanned)
        {
            if (_movable is null) return;
            foreach (var s in _movable)
                if (s.Cols[0] >= first && !GivenUp(s)) PutOn(s, 0);
            if (asPlanned) return;
            foreach (var s in _movable)
            {
                if (s.Cols[0] < first || s.Cols[0] >= _windowStop || GivenUp(s)) continue;
                var turn = PitchesInTurn(s, NotesBeside(null, s));
                int fit = turn.Count(p => p.Cost < 1);
                if (fit > 1) PutOn(s, turn[(int)(Jitter(s.Slot, s.Cols[0], -203) * fit) % fit].At);
            }
        }

        /// <summary>How often a planned note is refused before its statement is given up: a statement
        /// that may stand on several pitches is refused so often on each.</summary>
        private int PitchesOfTheStatementAt(int slot, int col)
        {
            if (_movable is not null)
                foreach (var s in _movable)
                    if (s.Slot == slot && Array.IndexOf(s.Cols, col) >= 0) return s.Pitches.Length;
            return 1;
        }

        /// <summary>The share of the bars in which a voice may not take a minim of rest of its own accord,
        /// where its statements are given rests before them: such a rest begins a phrase without the
        /// soggetto.</summary>
        internal static double OwnRestWithheldShare = 0.6;

        private bool RestOfItsOwnWithheld(int slot, int g)
            => _movable is not null && Cadences.LineEndingClosePlanner.Roll(_req.Seed, g, slot, 0x203E) < OwnRestWithheldShare;

        // ── A statement is kept or given up as a whole ──

        private int[][] _entryKeyOfGiven = Array.Empty<int[]>();   // [slot][given]

        /// <summary>Under which number a planned note's statement is kept or given up. Until ruling
        /// C203 first amendment that was the note's phrase, so a statement that ran on into the
        /// next phrase lost its last notes when the voice's entry THERE was given up; now every
        /// statement has a number of its own (its first note's phrase where that is free).</summary>
        private int LayEntryKeys(int voiceCount)
        {
            _entryKeyOfGiven = new int[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _entryKeyOfGiven[v] = (int[])_phraseOfGiven.Clone();
            int most = Math.Max(1, _phraseCount);
            if (!_req.SoggettoNotesKeptClear || _req.ImitationPlans is not { Count: > 0 } points) return most;
            var taken = new HashSet<int>[voiceCount];
            var next = new int[voiceCount];
            for (int v = 0; v < voiceCount; v++) { taken[v] = new(); next[v] = Math.Max(1, _phraseCount); }
            foreach (var point in points)
                foreach (var entry in point.Entries)
                {
                    if (entry.Slot < 0 || entry.Slot >= voiceCount || entry.EntryGivenIndex < 0 || entry.EntryGivenIndex >= _phraseOfGiven.Length) continue;
                    int key = _phraseOfGiven[entry.EntryGivenIndex];
                    if (key < 0 || !taken[entry.Slot].Add(key)) key = next[entry.Slot]++;
                    _entryKeyOfGiven[entry.Slot][entry.EntryGivenIndex] = key;
                    foreach (var pin in entry.Pins)
                        if (pin.GivenIndex >= 0 && pin.GivenIndex < _phraseOfGiven.Length) _entryKeyOfGiven[entry.Slot][pin.GivenIndex] = key;
                    most = Math.Max(most, next[entry.Slot]);
                }
            return most;
        }

        private int EntryKeyAt(int slot, int col)
            => _req.SoggettoNotesKeptClear && _columns[col].GivenIndex is >= 0 and int g && g < _entryKeyOfGiven[slot].Length
                ? _entryKeyOfGiven[slot][g] : _columns[col].Phrase;

        private bool EntryGivenUp(int slot, int key) => key >= 0 && key < _entryAbandoned[slot].Length && _entryAbandoned[slot][key];

        private sealed record BesideVoice(int Rank, List<(long Start, long End, int Pitch)> Notes);

        /// <summary>Every other voice's notes from the statement's first to its last, with the one
        /// before and the one after: written, given, or still planned.</summary>
        private List<BesideVoice> NotesBeside(PhaseState? st, MovableStatement s)
        {
            long from = s.Starts[0], to = s.Ends[^1];
            var beside = new List<BesideVoice>();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == s.Slot) continue;
                var notes = new List<(long, long, int)>();
                int local = st is null ? -1 : st.Voices.IndexOf(v);
                var line = _committed[v] ?? (local >= 0 ? st!.Assignment[local] : null);
                if (line is not null)
                {
                    int first = Math.Max(0, SoundingStartOf(v, s.Cols[0]));
                    if (first > 0 && PrevStartOf(v, s.Cols[0]) is int before && before >= 0) first = before;
                    for (int u = first; u < _columns.Length; u++)
                    {
                        if (!_startsHere[v][u] || line[u] is not int pitch) continue;
                        notes.Add((_columns[u].Start, _columns[u].Start + SlotLength(v, u), pitch));
                        if (_columns[u].Start >= to) break;
                    }
                }
                if (_committed[v] is null)
                {
                    long written = notes.Count > 0 ? notes[^1].Item2 : long.MinValue;
                    foreach (var sp in _futurePinSpans[v])
                        if (sp.Start >= written && sp.End > from && sp.Start < to
                            && !EntryGivenUp(v, sp.Phrase))
                            notes.Add((sp.Start, sp.End, sp.Pitch));
                    foreach (var sp in _futureCadencePinSpans[v])
                        if (sp.Start >= written && sp.End > from && sp.Start < to
                            && !(sp.Phrase >= 0 && sp.Phrase < _planAbandoned[v].Length && _planAbandoned[v][sp.Phrase]))
                            notes.Add((sp.Start, sp.End, sp.Pitch));
                    notes.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                }
                if (notes.Count > 0) beside.Add(new BesideVoice(_registerRank[v], notes));
            }
            foreach (var given in _req.FixedVoices)
            {
                if (!given.Sounding || !given.JudgePairwise) continue;
                var notes = new List<(long, long, int)>();
                foreach (var ev in given.Events)
                    if (ev.StartChronons + ev.LengthChronons > from && ev.StartChronons < to)
                        notes.Add((ev.StartChronons, ev.StartChronons + ev.LengthChronons, ev.Pitch));
                if (notes.Count > 0) beside.Add(new BesideVoice(-1, notes));
            }
            return beside;
        }

        /// <summary>How far the statement, sung on <paramref name="pitches"/>, clashes with the notes
        /// beside it: 1 and more for a dissonance no rule of the style would license or a move in
        /// parallel fifths, octaves or unisons, less for what the search may yet license (a
        /// suspension, a passing minim) or only likes less (a unison struck together, a crossing).</summary>
        private static double ClashesOf(MovableStatement s, int[] pitches, List<BesideVoice> beside)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE, half = whole / 2, crotchet = whole / 4;
            double cost = 0;
            for (int i = 0; i < pitches.Length; i++)
            {
                long a = s.Starts[i], b = s.Ends[i];
                int p = pitches[i];
                bool ownPasses = b - a <= crotchet && a % half != 0
                    && i > 0 && Math.Abs(p - pitches[i - 1]) is 1 or 2
                    && i + 1 < pitches.Length && Math.Abs(pitches[i + 1] - p) is 1 or 2;
                foreach (var voice in beside)
                {
                    var notes = voice.Notes;
                    for (int j = 0; j < notes.Count; j++)
                    {
                        var (start, end, q) = notes[j];
                        if (start >= b) break;
                        if (end <= a) continue;
                        long moment = Math.Max(a, start);
                        int apart = Math.Abs(p - q) % 12;
                        bool dissonant = apart is 1 or 2 or 6 or 10 or 11
                            || (apart == 5 && Math.Min(p, q) <= LowestAt(beside, moment, p));
                        if (dissonant)
                        {
                            bool byStep = j > 0 && notes[j - 1].End == start && Math.Abs(notes[j - 1].Pitch - q) is 1 or 2
                                && j + 1 < notes.Count && notes[j + 1].Start == end && Math.Abs(notes[j + 1].Pitch - q) is 1 or 2;
                            bool resolvesDown = j + 1 < notes.Count && notes[j + 1].Start == end && q - notes[j + 1].Pitch is 1 or 2;
                            if (start > a) cost += byStep && end - start <= crotchet && start % half != 0 ? 0
                                : byStep && end - start <= half && start % whole != 0 ? 0.3 : 1;
                            else if (ownPasses) cost += 0.1;
                            else if (start < a) cost += a % half == 0 && resolvesDown && end - a <= half && b >= end ? 0.5 : 1;
                            else cost += 1;
                        }
                        else if (apart == 0 && p == q && start == a) cost += 0.1;
                        // Two notes each, moving the same way at one moment, a fifth or an octave apart before and after.
                        if (start == a && i > 0 && s.Ends[i - 1] == a && j > 0 && notes[j - 1].End == start)
                        {
                            int p0 = pitches[i - 1], q0 = notes[j - 1].Pitch;
                            if (p != p0 && q != q0 && p > p0 == q > q0
                                && Math.Abs(p0 - q0) % 12 is int gap && gap is 0 or 7 && apart == gap) cost += 1;
                        }
                    }
                }
            }
            return cost;
        }

        private static int LowestAt(List<BesideVoice> beside, long moment, int own)
        {
            int lowest = own;
            foreach (var voice in beside)
                foreach (var (start, end, pitch) in voice.Notes)
                    if (start <= moment && end > moment && pitch < lowest) lowest = pitch;
            return lowest;
        }

        /// <summary>The request's plans with every moved statement on the pitches it stands on now; the
        /// plans themselves where none was moved.</summary>
        private IReadOnlyList<Imitation.ImitationPlanEntry>? PlansAsSung()
        {
            if (_movable is null || _movable.All(s => s.At == 0) || _req.ImitationPlans is not { } points) return _req.ImitationPlans;
            var sung = points.Select(point => point with { Entries = point.Entries.ToArray() }).ToArray();
            foreach (var s in _movable)
            {
                var entry = points[s.Point].Entries[s.Entry];
                ((Imitation.ImitationEntry[])sung[s.Point].Entries)[s.Entry] = entry with
                {
                    Pins = entry.Pins.Select((pin, i) => pin with { Pitch = s.Now[i] }).ToArray(),
                };
            }
            return sung;
        }
    }
}
