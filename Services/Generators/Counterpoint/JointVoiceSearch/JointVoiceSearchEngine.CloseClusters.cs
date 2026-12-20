using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C193 (2026-12-20), his finding in a piece with a given melody, measure 12 beat 2:
    // "tone cluster: G, A, B, C. That cannot be right." The top voice's C (D, C, D) and the second
    // voice's A (B, A, G) struck together as crotchets against a held B and a held G. Four pitches
    // that lie step by step, each a second from the next, sound together at 21 crotchets of
    // Palestrina's 499 four-voice movements: two voices strike there every time, and at 14 of the
    // 21 the two come the same way and leave the same way. The rule: such a place stands only
    // where exactly two voices strike, both come by the same way from the note before (no rest
    // between) and both leave the same way. A note a plan or the user fixes is not judged.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's value (SonorityProfile).
        private bool _fourCloseOnlyStruckInParallel;

        private void ReadCloseClusters()
            => _fourCloseOnlyStruckInParallel =
                ProbeOpeningAndForms.TryGetValue(nameof(SonorityProfile.FourPitchesStepByStepNotStruckInParallelRefused), out double probe)
                && _req.SonorityProfile is not null
                    ? probe > 0 : _req.SonorityProfile?.FourPitchesStepByStepNotStruckInParallelRefused == true;

        /// <summary>The refusal's name where the note makes, or holds through, or leaves a place
        /// where four pitches lie step by step and the notes struck there do not come and leave
        /// the same way; null otherwise.</summary>
        private string? FourCloseRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
        {
            if (!_fourCloseOnlyStruckInParallel || planned) return null;
            const string name = "four-pitches-step-by-step";
            int slot = st.Voices[local];
            long end = _columns[col].Start + length;
            for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                if (FourCloseBadlyStruckAt(st, local, u, pitch, struckHere: u == col, ownNext: null)) return name;
            // The note before this one was struck at such a place: this note is how it leaves.
            int before = PrevStartOf(slot, col);
            if (before >= 0 && ContiguousWithPrev(slot, col) && StandingPitch(st, slot, before) is int left
                && FourCloseBadlyStruckAt(st, local, before, left, struckHere: true, ownNext: pitch, onlyTheLeaving: true)) return name;
            return null;
        }

        /// <summary>The same for a note already written that the next bar's rhythm holds on.</summary>
        private bool FourCloseHeldOn(PhaseState st, int local, int holderCol, int pitch, long length)
        {
            if (!_fourCloseOnlyStruckInParallel) return false;
            long end = _columns[holderCol].Start + length;
            for (int u = holderCol; u < _columns.Length && _columns[u].Start < end; u++)
                if (FourCloseBadlyStruckAt(st, local, u, pitch, struckHere: u == holderCol, ownNext: null)) return true;
            return false;
        }

        /// <summary>Whether, with this voice on <paramref name="pitch"/>, four of the pitches
        /// sounding at the column lie step by step and the place is not Palestrina's usual one:
        /// read at crotchets only.</summary>
        private bool FourCloseBadlyStruckAt(PhaseState st, int local, int u, int pitch, bool struckHere, int? ownNext, bool onlyTheLeaving = false)
        {
            if (_columns[u].Start % Crotchet != 0) return false;
            int slot = st.Voices[local];
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, u, others);
                if (others.Count < 3) return false;
                Span<int> p = stackalloc int[others.Count + 1];
                for (int i = 0; i < others.Count; i++) p[i] = others[i].Pitch;
                p[others.Count] = pitch;
                p.Sort();
                int run = 1, best = 1;
                for (int i = 1; i < p.Length; i++)
                {
                    int gap = p[i] - p[i - 1];
                    if (gap == 0) continue;
                    run = gap <= 2 ? run + 1 : 1;
                    if (run > best) best = run;
                }
                if (best < 4) return false;

                // The voices that strike here, each with the way it comes and the way it leaves.
                int struck = 0, come = 0, leave = 0;
                bool comeAlike = true, leaveAlike = true, leaveKnown = true;
                void Take(int? prev, int here, int? next)
                {
                    struck++;
                    int c = prev is int b ? Math.Sign(here - b) : 0;
                    if (c == 0 || (struck > 1 && c != come)) comeAlike = false;
                    come = c;
                    if (next is not int n) { leaveKnown = false; return; }
                    int l = Math.Sign(n - here);
                    if (l == 0 || (leave != 0 && l != leave)) leaveAlike = false;
                    leave = l;
                }
                if (struckHere)
                {
                    int before = PrevStartOf(slot, u);
                    int after = NextStartOf(slot, u);
                    Take(before >= 0 && ContiguousWithPrev(slot, u) ? StandingPitch(st, slot, before) : null, pitch,
                        ownNext ?? (after >= 0 && after < _columns.Length ? StandingPitch(st, slot, after) : null));
                }
                foreach (var o in others)
                {
                    if (!o.AttacksHere) continue;
                    bool joined = o.IsFree ? ContiguousWithPrev(o.FreeSlotOrFixed, u) : u > 0 && _fixedPitch[o.FreeSlotOrFixed][u - 1] is not null;
                    Take(joined ? o.Prev : null, o.Pitch, o.Next);
                }
                // Looking back from the next note, only the leaving is judged: the place itself was judged when it was made.
                if (struck != 2 || !comeAlike) return !onlyTheLeaving;
                // How a struck note leaves is judged when both next notes are written.
                return leaveKnown && !leaveAlike;
            }
            finally { ReturnOthers(others); }
        }
    }
}
