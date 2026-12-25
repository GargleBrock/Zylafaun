using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C199 (2026-12-23, his "And, yes, build it that way in the Lassus branch"): a voice
    // generated late completes the triad. Found on Lassus's pieces: with four voices sounding
    // the program had a complete triad 58% of the time, Lassus 74 to 95. In half of the places
    // where a late voice struck and left the triad incomplete, every note that would complete
    // it was refused: the voice stood where none could be reached. The price on an incomplete
    // triad (ruling C176) reads only the moment a note is struck. Here the late voices, one or
    // two, are given a table that looks ahead over the whole piece (CompleteTriadsAheadTable),
    // the voices generated before them standing complete, and each candidate note pays for the
    // incomplete harmony it leads to. It is a price, never a refusal. (As first built the search
    // also went back a few times where every note open to a voice cost well more than was
    // necessary; ruling C200 took that out: it completed no more triads and lost pieces.)
    // The style's value CompleteTriadStrength; 0, as Palestrina's is, makes no table and
    // changes nothing.
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>The style's value: the price of one crotchet in which three or more voices
        /// sound without a complete triad, counted ahead (0 = off). Per thread.</summary>
        [ThreadStatic] internal static double ProbeCompleteTriadStrength;

        /// <summary>Test program only: other costs than the table's own. Null in the app.</summary>
        internal static CompleteTriadsAheadTable.Costs? ProbeCompleteTriadCosts;
        private static readonly CompleteTriadsAheadTable.Costs BuiltTriadCosts = new();
        private static CompleteTriadsAheadTable.Costs TriadCosts => ProbeCompleteTriadCosts ?? BuiltTriadCosts;

        private CompleteTriadsAheadTable? _triadsAhead;      // the table of the phase now running
        private int[] _triadsAheadSlots = Array.Empty<int>();
        private long _triadsAheadStart;

        /// <summary>Makes the table before a phase of one or two voices with two or more
        /// others standing complete (or given); none otherwise.</summary>
        private void PrepareCompleteTriadsAhead(List<int> phaseVoices)
        {
            _triadsAhead = null;
            if (ProbeCompleteTriadStrength <= 0 || phaseVoices.Count is not (1 or 2)) return;
            var ranks = new List<int>();
            var standing = VoicesStandingBeside(phaseVoices, ranks);
            if (standing.Count + phaseVoices.Count < 3 || standing.Count == 0) return;

            long crotchet = Crotchet;
            long start = _columns[0].Start, end = _givenEnd[_givenCount - 1];
            // C203 first amendment: where the voices go a few bars at a time, those bars and two more.
            if (_goesBack && _windowFrom < _columns.Length)
            {
                start = _columns[_firstColumnOfGiven[Math.Max(0, _columns[_windowFrom].GivenIndex)]].Start;
                if (_windowStop < _columns.Length) end = Math.Min(end, _columns[_windowStop].Start + 8 * crotchet);
            }
            if (end <= start || (end - start) / crotchet > 8192) return;
            int count = (int)((end - start + crotchet - 1) / crotchet);

            // Each voice's pitches: those of the mode in its range, and its planned tones.
            var plans = phaseVoices.Select(PlannedTonesOf).ToArray();
            var pitches = new int[phaseVoices.Count][];
            for (int i = 0; i < pitches.Length; i++)
            {
                var window = _req.FreeSlots[phaseVoices[i]].Window;
                var own = new SortedSet<int>(plans[i].Select(t => t.Pitch));
                for (int p = window.Lowest; p <= window.Highest; p++)
                    if (_req.Mode.IsInMode(p)) own.Add(p);
                if (own.Count is 0 or > 62) return;
                pitches[i] = own.ToArray();
            }

            var place = new int[count];
            var planned = pitches.Select(_ => new int[count]).ToArray();
            var standingAt = new CompleteTriadsAheadTable.Standing[count][];
            var here = new List<CompleteTriadsAheadTable.Standing>();
            for (int k = 0; k < count; k++)
            {
                long time = start + k * crotchet;
                int col = ColumnAtOrBefore(time), g = col < 0 ? -1 : _columns[col].GivenIndex;
                bool inAGiven = g >= 0 && time < _givenEnd[g];
                place[k] = inAGiven ? (int)((time - _columns[_firstColumnOfGiven[g]].Start) / crotchet % 4) : k % 4;
                for (int i = 0; i < pitches.Length; i++)
                    planned[i][k] = !inAGiven || (_givenRemoved[phaseVoices[i]] is { } removed && removed[g])
                        ? CompleteTriadsAheadTable.Rests : CompleteTriadsAheadTable.Free;
                here.Clear();
                for (int v = 0; v < standing.Count; v++)
                    if (StandingAt(standing[v], time, crotchet, start) is { } note) here.Add(note with { Rank = ranks[v] });
                standingAt[k] = here.ToArray();
            }
            for (int i = 0; i < pitches.Length; i++)
                foreach (var (from, to, pitch) in plans[i])
                    for (long t = Math.Max(from, start); t < to; t += crotchet)
                        if ((t - start) % crotchet == 0 && (t - start) / crotchet is long k && k < count && planned[i][k] == CompleteTriadsAheadTable.Free)
                            planned[i][k] = Array.BinarySearch(pitches[i], pitch);

            _triadsAheadSlots = phaseVoices.ToArray();
            _triadsAheadStart = start;
            _triadsAhead = CompleteTriadsAheadTable.Build(new CompleteTriadsAheadTable.Input
            {
                PlaceInBar = place, StandingAt = standingAt, Pitches = pitches, Planned = planned,
                Ranks = phaseVoices.Select(v => _registerRank[v]).ToArray(),
                // Ruling C200: the style's prices on crossed voices and on a minor triad, on the
                // table's own scale.
                Costs = TriadCosts with
                {
                    Crossed = ProbeVoiceCrossingPrice / ProbeCompleteTriadStrength,
                    MinorTriad = ProbeMinorTriadPrice / ProbeCompleteTriadStrength,
                    RootMoves = ProbeRootMovePrices?.Select(p => p / ProbeCompleteTriadStrength).ToArray(),
                },
            });
        }

        /// <summary>The voices a phase finds complete: the given voices that sound and are
        /// judged, and those generated before; each sorted by start, one note at a time.</summary>
        private List<IReadOnlyList<CompletableNoteTable.StandingNote>> VoicesStandingBeside(List<int> phaseVoices, List<int>? ranks = null)
        {
            var standing = new List<IReadOnlyList<CompletableNoteTable.StandingNote>>();
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                var given = _req.FixedVoices[f];
                if (!given.Sounding || !given.JudgePairwise) continue;
                var notes = given.Events.OrderBy(e => e.StartChronons)
                    .Select(e => new CompletableNoteTable.StandingNote(e.StartChronons, e.StartChronons + e.LengthChronons, e.Pitch))
                    .ToList();
                for (int i = 0; i + 1 < notes.Count; i++)
                    if (notes[i].End > notes[i + 1].Start) notes[i] = notes[i] with { End = notes[i + 1].Start };
                if (notes.Count == 0) continue;
                standing.Add(notes);
                ranks?.Add(-1);   // a given voice has no place of its own among the generated ones
            }
            for (int s = 0; s < _committed.Length; s++)
            {
                if (_committed[s] is not { } written || phaseVoices.Contains(s)) continue;
                var notes = new List<CompletableNoteTable.StandingNote>();
                for (int c = 0; c < _columns.Length; c++)
                    if (_startsHere[s][c] && written[c] is int pitch)
                        notes.Add(new CompletableNoteTable.StandingNote(
                            _columns[c].Start, _columns[c].Start + SlotLength(s, c), pitch));
                if (notes.Count == 0) continue;
                standing.Add(notes);
                ranks?.Add(_registerRank[s]);
            }
            return standing;
        }

        /// <summary>The tones the cadence plans and the entries fix for a voice, as spans of
        /// time, those given up left out.</summary>
        private List<(long From, long To, int Pitch)> PlannedTonesOf(int slot)
        {
            var tones = new List<(long, long, int)>();
            foreach (var s in _futureCadencePinSpans[slot])
                if (!(s.Phrase >= 0 && s.Phrase < _planAbandoned[slot].Length && _planAbandoned[slot][s.Phrase]))
                    tones.Add((s.Start, s.End, s.Pitch));
            foreach (var s in _futurePinSpans[slot])
                if (!EntryGivenUp(slot, s.Phrase))
                    tones.Add((s.Start, s.End, s.Pitch));
            return tones;
        }

        private static CompleteTriadsAheadTable.Standing? StandingAt(
            IReadOnlyList<CompletableNoteTable.StandingNote> notes, long time, long crotchet, long start)
        {
            int lo = 0, hi = notes.Count - 1, at = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (time < notes[mid].Start) hi = mid - 1;
                else if (time >= notes[mid].End) lo = mid + 1;
                else { at = mid; break; }
            }
            if (at < 0) return null;
            var n = notes[at];
            bool struck = n.Start == time;
            int before = struck && at > 0 && notes[at - 1].End == time ? notes[at - 1].Pitch : -1;
            // A passing or neighbour note: a crotchet or less off the minim grid, reached and left by step.
            bool passing = struck && n.End - n.Start <= crotchet && (time - start) % (2 * crotchet) != 0
                && before >= 0 && Math.Abs(n.Pitch - before) is 1 or 2
                && at + 1 < notes.Count && notes[at + 1].Start == n.End && Math.Abs(notes[at + 1].Pitch - n.Pitch) is 1 or 2;
            bool resolvesDown = at + 1 < notes.Count && notes[at + 1].Start == n.End && n.Pitch - notes[at + 1].Pitch is 1 or 2;
            return new CompleteTriadsAheadTable.Standing(n.Pitch, struck, before, passing, resolvesDown);
        }

        /// <summary>One decision as the table reads it.</summary>
        private struct TriadsAheadReading
        {
            public bool Asked;
            public int Crotchet, Voice, Length, Before, PartnerBefore, Known;
            public double Least;
        }

        private readonly int[] _triadsAheadPartner = new int[CompleteTriadsAheadTable.PartnerReach];

        /// <summary>Reads a decision once, before its candidates are weighed.</summary>
        private TriadsAheadReading ReadTriadsAhead(PhaseState st, int local, int col, long until)
        {
            if (_triadsAhead is not { } table) return default;
            int slot = st.Voices[local], voice = Array.IndexOf(_triadsAheadSlots, slot);
            long time = _columns[col].Start, crotchet = Crotchet;
            int k = (int)((time - _triadsAheadStart) / crotchet);
            if (voice < 0 || k < 0 || k >= table.Crotchets) return default;
            var r = new TriadsAheadReading { Asked = true, Crotchet = k, Voice = voice };
            long from = _triadsAheadStart + k * crotchet;
            r.Length = (int)Math.Max(1, (until - from + crotchet - 1) / crotchet);
            r.Before = IndexSoundingAt(st, local, voice, from - 1) ?? table.Silence(voice);
            int partner = 1 - voice;
            r.PartnerBefore = table.Voices > 1 ? table.Silence(partner) : 0;
            if (table.Voices > 1)
            {
                int partnerLocal = st.Voices.IndexOf(_triadsAheadSlots[partner]);
                r.PartnerBefore = IndexSoundingAt(st, partnerLocal, partner, from - 1) ?? r.PartnerBefore;
                while (r.Known < _triadsAheadPartner.Length
                       && IndexSoundingAt(st, partnerLocal, partner, from + r.Known * crotchet) is int written)
                    _triadsAheadPartner[r.Known++] = written;
            }
            r.Least = table.From(k, voice, r.Before, r.PartnerBefore);
            return r;
        }

        /// <summary>The table's index of the note the voice has written that sounds at the time;
        /// null where none is written there.</summary>
        private int? IndexSoundingAt(PhaseState st, int local, int voice, long time)
        {
            int col = time < _columns[0].Start ? -1 : ColumnAtOrBefore(time);
            if (col < 0) return null;
            int slot = st.Voices[local], began = SoundingStartOf(slot, col);
            if (began < 0 || st.Assignment[local][began] is not int pitch
                || _columns[began].Start + SlotLength(slot, began) <= time) return null;
            int index = _triadsAhead!.IndexOf(voice, pitch);
            return index < 0 ? null : index;
        }

        /// <summary>What a candidate pays for the incomplete harmony it leads to, over the least
        /// any note could.</summary>
        private double CompleteTriadsAheadPrice(in TriadsAheadReading r, int pitch)
        {
            if (!r.Asked) return 0;
            var table = _triadsAhead!;
            int index = table.IndexOf(r.Voice, pitch);
            if (index < 0) return 0;
            double cost = table.Weigh(r.Crotchet, r.Voice, index, r.Length, r.Before, r.PartnerBefore, _triadsAheadPartner.AsSpan(0, r.Known));
            return ProbeCompleteTriadStrength * Math.Min(cost - r.Least, 12);
        }
    }
}
