using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C197 (2026-12-21), his finding in check 261, measure 12 beats 3 and 4 into measure 13:
    // "E minor root-position triad; d minor seventh root position; e minor, root position. Never
    // heard that in Palestrina, though in some late 19th and early 20th-century composers." On beat
    // 4 every one of the four voices left its note for a new pitch at once. Counted per 1,000 bars,
    // four voices sounding, every voice moving to a new pitch at once on beat 2 or 4: Palestrina
    // 0.34 (17 places in 49,599 bars; a seventh chord there twice), the program's own pieces 4.41,
    // the pieces on a given melody 32.9. On beats 1 and 3 it is his ordinary practice (104 per
    // 1,000 bars). The rule: where four or more voices sound, they do not all move to a new pitch
    // at once on the second or the fourth crotchet of a bar. A note a plan or the user fixes is
    // not judged.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's value (SonorityProfile).
        private bool _everyVoiceMovingOnBeatTwoOrFourRefused;

        private void ReadMovingAtOnce()
            => _everyVoiceMovingOnBeatTwoOrFourRefused =
                ProbeOpeningAndForms.TryGetValue(nameof(SonorityProfile.EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused), out double probe)
                && _req.SonorityProfile is not null
                    ? probe > 0 : _req.SonorityProfile?.EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused == true;

        /// <summary>The refusal's name where the note, struck on the second or the fourth crotchet
        /// of a bar, is a new pitch after the voice's note before, and every other sounding voice
        /// (three or more) also strikes a new pitch there after its own note before; null otherwise.</summary>
        private string? EveryVoiceMovesAtOnceRefusal(PhaseState st, int local, int col, int pitch, bool planned)
        {
            if (!_everyVoiceMovingOnBeatTwoOrFourRefused || planned) return null;
            if (CrotchetPlaceOf(col) is not (1 or 3)) return null;
            int slot = st.Voices[local];
            int before = PrevStartOf(slot, col);
            if (before < 0 || !ContiguousWithPrev(slot, col) || StandingPitch(st, slot, before) is not int was || was == pitch) return null;
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, col, others);
                if (others.Count < 3) return null;
                foreach (var o in others)
                {
                    if (!o.AttacksHere || o.Prev is not int prev || prev == o.Pitch) return null;
                    bool joined = o.IsFree ? ContiguousWithPrev(o.FreeSlotOrFixed, col) : col > 0 && _fixedPitch[o.FreeSlotOrFixed][col - 1] is not null;
                    if (!joined) return null;
                }
                return "every-voice-moves-on-beat-two-or-four";
            }
            finally { ReturnOthers(others); }
        }
    }
}
