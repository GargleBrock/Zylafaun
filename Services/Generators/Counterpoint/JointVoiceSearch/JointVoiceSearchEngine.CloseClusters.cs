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
    //
    // FIRST AMENDMENT (2026-12-22), his order "look into measure 12 beat 4 of 262": the top voice's
    // C5 (B, C, E), the melody's F4 (G, F, G) and the lowest voice's D4 (E, D, C) struck together
    // against a held E4: the note names C, D, E, F, three of the pitches next to each other and
    // the fourth in another octave, so the rule above saw nothing. Such a place (four note names
    // step by step, three of the pitches a second apart, the fourth name a step outside them in
    // another octave) stands at 84 crotchets of Palestrina's 49,599 bars (1.69 per 1,000);
    // exactly two voices strike at 81 of them, three at 2. In the 48 pieces on a given melody:
    // 8 places (5.26 per 1,000), three voices striking at 3. The rule, a value of its own: at
    // such a place no more than two voices strike; the given melody's strike is counted. How the
    // two come and leave is not judged there. His word: "yes, build it on a switch".
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's values (SonorityProfile).
        private bool _fourCloseOnlyStruckInParallel;
        private bool _fourNamesStruckByThreeRefused;

        private void ReadCloseClusters()
        {
            _fourCloseOnlyStruckInParallel =
                ProbeOpeningAndForms.TryGetValue(nameof(SonorityProfile.FourPitchesStepByStepNotStruckInParallelRefused), out double probe)
                && _req.SonorityProfile is not null
                    ? probe > 0 : _req.SonorityProfile?.FourPitchesStepByStepNotStruckInParallelRefused == true;
            _fourNamesStruckByThreeRefused =
                ProbeOpeningAndForms.TryGetValue(nameof(SonorityProfile.FourNoteNamesStepByStepStruckByThreeVoicesRefused), out double names)
                && _req.SonorityProfile is not null
                    ? names > 0 : _req.SonorityProfile?.FourNoteNamesStepByStepStruckByThreeVoicesRefused == true;
        }

        private const string FourPitchesName = "four-pitches-step-by-step";
        private const string FourNoteNamesName = "four-note-names-step-by-step-three-strike";

        /// <summary>The refusal's name where the note makes, or holds through, or leaves a place
        /// where four pitches lie step by step and the notes struck there do not come and leave
        /// the same way, or (first amendment) makes or holds through a place where four note
        /// names lie step by step and three voices strike; null otherwise.</summary>
        private string? FourCloseRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
        {
            if ((!_fourCloseOnlyStruckInParallel && !_fourNamesStruckByThreeRefused) || planned) return null;
            int slot = st.Voices[local];
            long end = _columns[col].Start + length;
            for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                if (FourCloseBadlyStruckAt(st, local, u, pitch, struckHere: u == col, ownNext: null) is int kind && kind != 0)
                    return kind == 1 ? FourPitchesName : FourNoteNamesName;
            // The note before this one was struck at such a place: this note is how it leaves.
            int before = PrevStartOf(slot, col);
            if (before >= 0 && ContiguousWithPrev(slot, col) && StandingPitch(st, slot, before) is int left
                && FourCloseBadlyStruckAt(st, local, before, left, struckHere: true, ownNext: pitch, onlyTheLeaving: true) != 0) return FourPitchesName;
            return null;
        }

        /// <summary>The same for a note already written that the next bar's rhythm holds on.</summary>
        private bool FourCloseHeldOn(PhaseState st, int local, int holderCol, int pitch, long length)
        {
            if (!_fourCloseOnlyStruckInParallel && !_fourNamesStruckByThreeRefused) return false;
            long end = _columns[holderCol].Start + length;
            for (int u = holderCol; u < _columns.Length && _columns[u].Start < end; u++)
                if (FourCloseBadlyStruckAt(st, local, u, pitch, struckHere: u == holderCol, ownNext: null) != 0) return true;
            return false;
        }

        /// <summary>With this voice on <paramref name="pitch"/>, at the column: 1 where four of
        /// the sounding pitches lie step by step and the place is not Palestrina's usual one;
        /// 2 where four of the sounding note names lie step by step, three of the pitches next to
        /// each other and the fourth in another octave, and three or more voices strike; 0
        /// otherwise. Read at crotchets only.</summary>
        private int FourCloseBadlyStruckAt(PhaseState st, int local, int u, int pitch, bool struckHere, int? ownNext, bool onlyTheLeaving = false)
        {
            if (_columns[u].Start % Crotchet != 0) return 0;
            int slot = st.Voices[local];
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, u, others);
                if (others.Count < 3) return 0;
                Span<int> p = stackalloc int[others.Count + 1];
                for (int i = 0; i < others.Count; i++) p[i] = others[i].Pitch;
                p[others.Count] = pitch;
                p.Sort();
                int run = 1, best = 1;
                bool threeAndAName = false;
                for (int i = 1; i <= p.Length; i++)
                {
                    int gap = i < p.Length ? p[i] - p[i - 1] : int.MaxValue;
                    if (gap == 0) continue;
                    if (gap <= 2) { run++; if (run > best) best = run; continue; }
                    // A run ends at p[i - 1]: three pitches a second apart, and a fourth note name
                    // a step under the lowest of them or over the highest, in another octave.
                    if (run == 3 && FourthNameAStepOutside(p, i - 1)) threeAndAName = true;
                    run = 1;
                }
                bool pitches = _fourCloseOnlyStruckInParallel && best >= 4;
                bool names = !pitches && best == 3 && threeAndAName && _fourNamesStruckByThreeRefused;
                if (!pitches && !names) return 0;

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
                // First amendment: the note names. Only how many strike is judged, when the place is made.
                if (names) return struck >= 3 && !onlyTheLeaving ? 2 : 0;
                // Looking back from the next note, only the leaving is judged: the place itself was judged when it was made.
                if (struck != 2 || !comeAlike) return onlyTheLeaving ? 0 : 1;
                // How a struck note leaves is judged when both next notes are written.
                return leaveKnown && !leaveAlike ? 1 : 0;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>Whether, beside the three pitches a second apart that end at index
        /// <paramref name="last"/> of the sorted pitches, another sounding pitch has the note name
        /// a step under the lowest of the three or a step over the highest.</summary>
        private static bool FourthNameAStepOutside(ReadOnlySpan<int> sorted, int last)
        {
            int high = sorted[last], low = high;
            for (int i = last - 1, seen = 1; i >= 0 && seen < 3; i--)
                if (sorted[i] != low) { low = sorted[i]; seen++; }
            foreach (int q in sorted)
            {
                if (q >= low && q <= high) continue;
                int under = ((low - q) % 12 + 12) % 12, over = ((q - high) % 12 + 12) % 12;
                if (under is 1 or 2 || over is 1 or 2) return true;
            }
            return false;
        }
    }
}
