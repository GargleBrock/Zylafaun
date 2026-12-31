using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C198 (2026-12-22), his order "look into the heard parallel octaves", then "yes, build the
    // octaves rule". The rules for pairs of voices refuse parallel octaves between two voices. They
    // do not see octaves that are only HEARD: the highest and the lowest sounding pitch an octave
    // (or two) apart at one crotchet and again at the next, both moved the same way, where the
    // highest or the lowest pitch has passed to another voice because two voices cross (top staff
    // C5 to B4, second staff A4 up to D5, lowest staff C4 to D4: C over C, then D over D).
    // Counted at each crotchet with three or more voices sounding before and at it, per 1,000
    // bars, Palestrina's 499 four-voice movements / the 48 pieces on a given melody / the
    // program's own 136 pieces of 2026-12-19: through a crossing 0.60 (30 places in 49,599 bars) /
    // 3.29 / 5.58; where a voice stops or enters instead 1.77 / 1.32 / 3.17, which is not judged.
    // The rule: a note is not written where it makes such octaves through a crossing. Fifths heard
    // the same way are Palestrina's practice (2.54) and are not judged. A note a plan or the user
    // fixes is not judged. No value of the style, by his word ("as it's only 0.06% of occurrences
    // for Palestrina, I'm not sure it needs to be on a switch"): a measurement switch in the code only.
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>MEASUREMENT SWITCH, normally false: octaves heard through a crossing of voices
        /// may stand, as before ruling C198.</summary>
        [ThreadStatic] internal static bool ProbeOctavesThroughACrossingAllowed;

        [ThreadStatic] private static List<(int Voice, int Pitch)>? _crossingBefore;
        [ThreadStatic] private static List<(int Voice, int Pitch)>? _crossingNow;

        /// <summary>The refusal's name where the note, at a crotchet it sounds at, stands in
        /// parallel octaves heard between the highest and the lowest sounding pitch, one of the
        /// two having passed to another voice through a crossing; null otherwise.</summary>
        private string? OctavesThroughACrossingRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
        {
            if (ProbeOctavesThroughACrossingAllowed || planned) return null;
            long from = _columns[col].Start, end = from + length;
            for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
            {
                long at = _columns[u].Start;
                if (at % Crotchet != 0 || at < Crotchet) continue;
                if (OctavesHeardThroughACrossingAt(st, local, u, col, pitch)) return "octaves-heard-through-a-crossing";
            }
            return null;
        }

        /// <summary>Whether, with this voice's note of <paramref name="pitch"/> struck at column
        /// <paramref name="col"/>, the sonority a crotchet before column <paramref name="u"/> and
        /// the one at it (three voices or more each time) have their highest and lowest pitches an
        /// octave or octaves apart both times, both moved the same way, not by the same two voices,
        /// and the highest or the lowest has passed between two voices that sound both times.</summary>
        private bool OctavesHeardThroughACrossingAt(PhaseState st, int local, int u, int col, int pitch)
        {
            var now = _crossingNow ??= new List<(int, int)>();
            var before = _crossingBefore ??= new List<(int, int)>();
            int earlier = ColumnAtOrBefore(_columns[u].Start - Crotchet);
            if (earlier < 0) return false;
            VoicesSoundingAt(st, local, u, col, pitch, now);
            if (now.Count < 3) return false;
            int h2 = int.MinValue, l2 = int.MaxValue;
            foreach (var (_, p) in now) { if (p > h2) h2 = p; if (p < l2) l2 = p; }
            if (h2 == l2 || (h2 - l2) % 12 != 0) return false;
            VoicesSoundingAt(st, local, earlier, col, pitch, before);
            if (before.Count < 3) return false;
            int h1 = int.MinValue, l1 = int.MaxValue;
            foreach (var (_, p) in before) { if (p > h1) h1 = p; if (p < l1) l1 = p; }
            if (h1 == l1 || (h1 - l1) % 12 != 0 || h1 == h2 || l1 == l2 || Math.Sign(h2 - h1) != Math.Sign(l2 - l1)) return false;
            int top = PassedHow(before, now, h1, h2), bottom = PassedHow(before, now, l1, l2);
            // 0 = the same voice; 1 = two voices cross; 2 = a voice stops or enters.
            return top == 1 || bottom == 1;
        }

        /// <summary>How the pitch <paramref name="was"/> of the earlier sonority and the pitch
        /// <paramref name="next"/> of the later one are joined: 0 = one voice sings both; 1 = two
        /// voices that sound both times (they cross); 2 = the later voice enters, or the earlier
        /// one stops.</summary>
        private static int PassedHow(List<(int Voice, int Pitch)> before, List<(int Voice, int Pitch)> now, int was, int next)
        {
            int earlierVoice = -1, laterVoice = -1;
            foreach (var (v, p) in before)
            {
                if (p != was) continue;
                foreach (var (w, q) in now) if (w == v && q == next) return 0;
                if (earlierVoice < 0) earlierVoice = v;
            }
            foreach (var (w, q) in now) if (q == next) { laterVoice = w; break; }
            bool laterSoundedBefore = false, earlierSoundsNow = false;
            foreach (var (v, _) in before) if (v == laterVoice) laterSoundedBefore = true;
            foreach (var (w, _) in now) if (w == earlierVoice) earlierSoundsNow = true;
            return laterSoundedBefore && earlierSoundsNow ? 1 : 2;
        }

        /// <summary>Every sounding voice with its pitch at a column: the given voices that sound,
        /// the written voices, and this voice (its note struck at <paramref name="col"/> where the
        /// column lies in it, its standing note before that). A voice's number: a given voice's
        /// index, or the count of given voices plus a written voice's.</summary>
        private void VoicesSoundingAt(PhaseState st, int local, int at, int col, int pitch, List<(int Voice, int Pitch)> into)
        {
            into.Clear();
            int given = _req.FixedVoices.Count, slot = st.Voices[local];
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, at, others);
                foreach (var o in others) into.Add((o.IsFree ? given + o.FreeSlotOrFixed : o.FreeSlotOrFixed, o.Pitch));
            }
            finally { ReturnOthers(others); }
            if (at >= col) { into.Add((given + slot, pitch)); return; }
            int began = SoundingStartOf(slot, at);
            if (began >= 0 && _columns[began].Start + SlotLength(slot, began) > _columns[at].Start
                && StandingPitch(st, slot, began) is int standing) into.Add((given + slot, standing));
        }
    }
}
