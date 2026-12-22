using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C196 (2026-12-21), his finding in pieces with a given melody: "a number of these pieces
    // have parallel triads, several in close proximity." Found: not parallel by voice but AS HEARD. A
    // complete triad in root position is followed a crotchet later by another in root position, and
    // every sounding pitch of the first has a pitch one step away, in one direction, in the second
    // (F, A, C to E, G, B). Two voices exchange pitches, so no pair of voices makes parallel fifths and
    // the rules for pairs see nothing. Per 1,000 bars: Palestrina 4.0, the program's own pieces 8.4,
    // the melody pieces 21.1; a second within two bars of one before: 0.3, 1.1, 3.3; with four voices
    // sounding both times (any position): 1.5, 4.3, 13.2. The same move in first inversion is
    // Palestrina's own practice (12.3 against the program's 4.2) and is not judged.
    // The rule as first built (his choice of three): refused where four voices sound at both chords,
    // and, where fewer sound, where another such move arrived within the two bars before. FIRST
    // AMENDMENT, the same day, on hearing the one move left in check 261: every such move is refused.
    // A note a plan or the user fixes is not judged.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's value (SonorityProfile).
        private bool _rootTriadsByStepRefused;

        private void ReadTriadsByStep()
            => _rootTriadsByStepRefused =
                ProbeOpeningAndForms.TryGetValue(nameof(SonorityProfile.RootPositionTriadsByStepAsHeardRefused), out double probe)
                && _req.SonorityProfile is not null
                    ? probe > 0 : _req.SonorityProfile?.RootPositionTriadsByStepAsHeardRefused == true;

        /// <summary>The refusal's name where the note, struck at the column, completes a root-position
        /// triad that the whole chord of the crotchet before reaches by step as heard, and the rule
        /// refuses the move; null otherwise. Read at crotchets only.</summary>
        private string? TriadByStepRefusal(PhaseState st, int local, int col, int pitch, bool planned)
        {
            if (!_rootTriadsByStepRefused || planned) return null;
            long at = _columns[col].Start;
            if (at % Crotchet != 0 || at < Crotchet) return null;
            int voices = WholeTriadArrivesByStep(st, local, at, pitch);
            if (voices == 0) return null;
            const string name = "root-triads-by-step-as-heard";
            // First amendment (his audit of check 261: "parallel triads are still there. F major to E
            // minor", a move with three voices the rule first let stand): every such move is refused,
            // however many voices sound.
            return name;
        }

        /// <summary>Whether the chord sounding a crotchet before <paramref name="time"/> and the chord
        /// at it are complete root-position triads, the second the first moved by step as heard:
        /// 0 = no; otherwise the smaller of the two chords' counts of sounding voices.
        /// <paramref name="ownPitch"/>: the pitch this voice strikes at the time (a candidate), or
        /// null to read the voice's standing note there.</summary>
        private int WholeTriadArrivesByStep(PhaseState st, int local, long time, int? ownPitch)
        {
            Span<int> a = stackalloc int[_req.FixedVoices.Count + _req.FreeSlots.Count];
            Span<int> b = stackalloc int[_req.FixedVoices.Count + _req.FreeSlots.Count];
            int nb = PitchesSoundingAt(st, local, time, ownPitch, b);
            if (nb < 3 || !RootPositionTriad(b[..nb])) return 0;
            int na = PitchesSoundingAt(st, local, time - Crotchet, null, a);
            if (na < 3 || !RootPositionTriad(a[..na])) return 0;
            foreach (int d in stackalloc int[] { 1, -1 })
                if (EveryPitchHasAStepIn(a[..na], b[..nb], d) && EveryPitchHasAStepIn(b[..nb], a[..na], -d))
                    return Math.Min(na, nb);
            return 0;
        }

        /// <summary>The pitches sounding at the time, one for each sounding voice, this voice's
        /// among them; the count.</summary>
        private int PitchesSoundingAt(PhaseState st, int local, long time, int? ownPitch, Span<int> into)
        {
            int col = ColumnAtOrBefore(time);
            if (col < 0) return 0;
            int n = 0;
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, col, others);
                foreach (var o in others) into[n++] = o.Pitch;
            }
            finally { ReturnOthers(others); }
            if (ownPitch is int own) into[n++] = own;
            else
            {
                int slot = st.Voices[local];
                int began = SoundingStartOf(slot, col);
                if (began >= 0 && _columns[began].Start + SlotLength(slot, began) > _columns[col].Start
                    && StandingPitch(st, slot, began) is int standing) into[n++] = standing;
            }
            return n;
        }

        /// <summary>The last column that begins at or before the time; −1 when none.</summary>
        private int ColumnAtOrBefore(long time)
        {
            int lo = 0, hi = _columns.Length - 1, found = -1;
            while (lo <= hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (_columns[mid].Start <= time) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return found;
        }

        /// <summary>Three note names that make a major, minor or diminished triad whose root is the
        /// lowest sounding pitch.</summary>
        private static bool RootPositionTriad(ReadOnlySpan<int> pitches)
        {
            int low = int.MaxValue, names = 0;
            foreach (int p in pitches) { if (p < low) low = p; names |= 1 << (((p % 12) + 12) % 12); }
            if (System.Numerics.BitOperations.PopCount((uint)names) != 3) return false;
            int r = ((low % 12) + 12) % 12;
            bool Has(int above) => (names & (1 << ((r + above) % 12))) != 0;
            return (Has(4) && Has(7)) || (Has(3) && Has(7)) || (Has(3) && Has(6));
        }

        /// <summary>Every pitch of the first chord has a pitch of the second one or two semitones
        /// away in the direction.</summary>
        private static bool EveryPitchHasAStepIn(ReadOnlySpan<int> from, ReadOnlySpan<int> to, int direction)
        {
            foreach (int p in from)
            {
                bool found = false;
                foreach (int o in to) if ((o - p) * direction is 1 or 2) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }
    }
}
