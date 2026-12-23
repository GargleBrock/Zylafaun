using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C192 (2026-12-19), his finding in "Aeolian seed 4, beat 3 rules", measure 89: the Tenor
    // B, A, B over G while the Alto holds the same B. Two rules. (1) A voice that steps down onto a
    // crotchet on the bar's second or fourth beat does not go back to the pitch it left while another
    // voice holds that very pitch. (2) A bar that begins with two crotchets after a minim, a longer
    // note or a rest does not go on with a minim. A note a plan or the user fixes is not judged.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's values (SonorityProfile and MelodicProfile).
        private bool _returnToAHeldPitchRefused, _crotchetPairBetweenMinimsRefused;

        private void ReadReturnsAndCrotchetPairs()
        {
            bool YesNo(string name, bool? own) =>
                ProbeOpeningAndForms.TryGetValue(name, out double probe) && own is not null ? probe > 0 : own == true;
            _returnToAHeldPitchRefused = YesNo(nameof(SonorityProfile.ReturnToAPitchAnotherVoiceHoldsRefused),
                _req.SonorityProfile?.ReturnToAPitchAnotherVoiceHoldsRefused);
            _crotchetPairBetweenMinimsRefused = YesNo(nameof(MelodicProfile.CrotchetPairAtBarStartBetweenMinimsRefused),
                _req.MelodicProfile?.CrotchetPairAtBarStartBetweenMinimsRefused);
        }

        // ── the return to a pitch another voice holds ──

        /// <summary>The refusal's name where the note goes back to a pitch another voice holds, or
        /// is the held note under such a return already written; null where it is neither.</summary>
        private string? ReturnToAHeldPitchRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
            => _returnToAHeldPitchRefused
                && (planned
                    // Second amendment: under a GIVEN voice's return a note a plan fixes is refused too.
                    ? !ProbePlannedNoteHeldUnderAGivenReturnAllowed && HeldUnderAReturn(st, local, col, pitch, length, givenVoicesOnly: true)
                    : ReturnsToAHeldPitch(st, local, col, pitch) || HeldUnderAReturn(st, local, col, pitch, length, givenVoicesOnly: false))
                ? "return-to-a-held-pitch" : null;

        /// <summary>MEASUREMENT SWITCH, normally false: a note a plan fixes may hold the pitch a
        /// given voice steps down from and back to, as before C192's second amendment.</summary>
        internal static bool ProbePlannedNoteHeldUnderAGivenReturnAllowed;

        /// <summary>Whether a voice's note at the column is a crotchet on the bar's second or
        /// fourth beat.</summary>
        private bool IsWeakCrotchet(int slot, int col)
            => _columns[col].Start % (2 * Crotchet) == Crotchet && SlotLength(slot, col) == Crotchet;

        private bool ReturnsToAHeldPitch(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            int below = PrevStartOf(slot, col);
            if (below <= 0 || !ContiguousWithPrev(slot, col) || !IsWeakCrotchet(slot, below) || !ContiguousWithPrev(slot, below)) return false;
            if (StandingPitch(st, slot, below) is not int steppedTo || pitch - steppedTo is not (1 or 2)) return false;
            if (StandingPitch(st, slot, PrevStartOf(slot, below)) != pitch) return false;
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, below, others);
                foreach (var o in others)
                {
                    if (o.AttacksHere || o.Pitch != pitch) continue;
                    long ends;
                    if (o.IsFree)
                    {
                        int from = SoundingStartOf(o.FreeSlotOrFixed, below);
                        ends = _columns[from].Start + SlotLength(o.FreeSlotOrFixed, from);
                    }
                    else ends = FixedNoteEnd(o.FreeSlotOrFixed, below);
                    if (ends >= _columns[col].Start) return true;
                }
                return false;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>The same from the held note's side: a voice already written, or a given voice
        /// (first amendment), steps down from <paramref name="pitch"/> and back to it while this
        /// note sounds. Second amendment (2026-12-22): where the note is one a plan fixes, only a
        /// GIVEN voice's return is read (<paramref name="givenVoicesOnly"/>): the given voice cannot
        /// give way and a plan can, so the planned note is refused as any other is. Found when
        /// ruling C198 changed one piece of ReturnsAndCrotchetPairsTests: the cadence plan's F4
        /// stood for a minim on the very pitch of the melody's F, E, F.</summary>
        private bool HeldUnderAReturn(PhaseState st, int local, int col, int pitch, long length, bool givenVoicesOnly)
        {
            long end = _columns[col].Start + length;
            var others = RentOthers();
            try
            {
                for (int u = col + 1; u < _columns.Length && _columns[u].Start + Crotchet <= end; u++)
                {
                    if (_columns[u].Start % (2 * Crotchet) != Crotchet) continue;
                    SoundingOthers(st, local, u, others);
                    foreach (var o in others)
                    {
                        if (givenVoicesOnly && o.IsFree) continue;
                        if (!o.AttacksHere || o.Prev != pitch || o.Next != pitch || pitch - o.Pitch is not (1 or 2)) continue;
                        int voice = o.FreeSlotOrFixed;
                        if (o.IsFree
                            ? IsWeakCrotchet(voice, u) && ContiguousWithPrev(voice, u) && ContiguousWithPrev(voice, NextStartOf(voice, u))
                            : !ProbeGivenVoicesReturnNotJudged && FixedCrotchetBetweenItsNeighbours(voice, u)) return true;
                    }
                }
                return false;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>MEASUREMENT SWITCH, normally false: the return a GIVEN voice makes is not
        /// judged, as before the first amendment, so a probe can make the same piece both ways.</summary>
        internal static bool ProbeGivenVoicesReturnNotJudged;

        /// <summary>Ruling C192, first amendment (2026-12-20): whether a given voice's note struck at
        /// the column is a crotchet with the note before it ending where it begins and the note
        /// after it beginning where it ends. The given voice cannot give way, so the held note does.</summary>
        private bool FixedCrotchetBetweenItsNeighbours(int f, int u)
        {
            if (u <= 0 || _fixedPitch[f][u - 1] is null) return false;
            long end = _columns[u].Start + Crotchet;
            if (FixedNoteEnd(f, u) != end) return false;
            for (int c = u + 1; c < _columns.Length; c++)
                if (_columns[c].Start >= end) return _columns[c].Start == end && _fixedAttacksHere[f][c];
            return false;
        }

        // ── two crotchets at a bar's start between minims ──

        /// <summary>Whether the note that ends where the column begins is a crotchet or shorter:
        /// what leads into a bar that begins with two crotchets and goes on with a minim.</summary>
        private bool AShortNoteLeadsInto(int slot, int col)
        {
            if (col <= 0) return false;
            int before = SoundingStartOf(slot, col - 1);
            if (before < 0) return false;
            long length = SlotLength(slot, before);
            return length <= Crotchet && _columns[before].Start + length == _columns[col].Start;
        }

        /// <summary>Whether a minim at the column, the bar's third beat, would follow two
        /// crotchets with which the bar begins after a minim, a longer note or a rest.</summary>
        private bool MinimAfterALoneCrotchetPair(int slot, int col)
        {
            if (!_crotchetPairBetweenMinimsRefused || CrotchetPlaceOf(col) != 2) return false;
            int second = PrevStartOf(slot, col);
            if (second <= 0 || CrotchetPlaceOf(second) != 1 || _columns[second].GivenIndex != _columns[col].GivenIndex || !ContiguousWithPrev(slot, col)) return false;
            int first = PrevStartOf(slot, second);
            return first >= 0 && CrotchetPlaceOf(first) == 0 && _columns[first].GivenIndex == _columns[col].GivenIndex
                && ContiguousWithPrev(slot, second) && !AShortNoteLeadsInto(slot, first);
        }
    }
}
