using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C190 (2026-12-16), his three findings in "Dorian seed 3, fifths and fourths":
    // B natural and B flat one straight after the other in two voices; the fifth of a
    // diminished triad falling silent while the root sounds on; and the weak opening. A note
    // the user set is not judged; a note a plan fixes is judged by the first rule only.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's values (SonorityProfile, "Openings" and "Notes against each other").
        private bool _otherFormStraightAfterRefused, _diminishedFifthSilentRefused, _openingChordOnItsRoot;
        private int _openingConsonantCrotchets;
        private double _openingSixthRefusedShare, _openingPassingRefusedShare, _openingLowestPrice, _openingLowestFifthShare, _openingLowestFourthShare;

        /// <summary>Test values that stand in for the style's, by the name of the style's value.
        /// Not per thread; empty in the app.</summary>
        internal static readonly Dictionary<string, double> ProbeOpeningAndForms = new();
        /// <summary>The opening's rules are asked of a planned note too (measurement only).</summary>
        internal static bool ProbeOpeningOfPlannedNotesToo;

        private void ReadOpeningAndForms()
        {
            var style = _req.SonorityProfile;
            double Value(string name, double? own) => ProbeOpeningAndForms.TryGetValue(name, out double probe) && style is not null ? probe : own ?? 0;
            double YesNo(string name, bool? own) => Value(name, own == true ? 1 : 0);
            _otherFormStraightAfterRefused = YesNo(nameof(SonorityProfile.OtherFormStraightAfterRefused), style?.OtherFormStraightAfterRefused) > 0;
            _diminishedFifthSilentRefused = YesNo(nameof(SonorityProfile.DiminishedFifthSilentUnderItsRootRefused), style?.DiminishedFifthSilentUnderItsRootRefused) > 0;
            _openingChordOnItsRoot = YesNo(nameof(SonorityProfile.OpeningChordOnItsRoot), style?.OpeningChordOnItsRoot) > 0;
            _openingConsonantCrotchets = (int)Value(nameof(SonorityProfile.OpeningConsonantMinimsForCrotchets), style?.OpeningConsonantMinimsForCrotchets);
            _openingSixthRefusedShare = Value(nameof(SonorityProfile.OpeningSixthRefusedShare), style?.OpeningSixthRefusedShare);
            _openingPassingRefusedShare = Value(nameof(SonorityProfile.OpeningPassingDissonanceRefusedShare), style?.OpeningPassingDissonanceRefusedShare);
            _openingLowestPrice = Value(nameof(SonorityProfile.OpeningLowestVoiceOtherDegreePrice), style?.OpeningLowestVoiceOtherDegreePrice);
            _openingLowestFifthShare = Value(nameof(SonorityProfile.OpeningLowestVoiceFifthPriceShare), style?.OpeningLowestVoiceFifthPriceShare);
            _openingLowestFourthShare = Value(nameof(SonorityProfile.OpeningLowestVoiceFourthPriceShare), style?.OpeningLowestVoiceFourthPriceShare);
            ReadHeldDissonances(Value);   // ruling C191
            ReadReturnsAndCrotchetPairs();   // ruling C192
            ReadCloseClusters();             // ruling C193
            ReadOpeningNoteLengths();        // ruling C195 first amendment
            ReadTriadsByStep();              // ruling C196
            ReadMovingAtOnce();              // ruling C197
        }

        private const long Crotchet = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
        private static int PcOf(int p) => ((p % 12) + 12) % 12;

        /// <summary>The refusal's name where the note breaks one of the three rules against what
        /// is written; null where it breaks none.</summary>
        private string? OpeningAndFormsRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
        {
            if (_otherFormStraightAfterRefused && OtherFormStraightAfter(st, local, col, pitch, length)) return "other-form-straight-after";
            if (planned && !ProbeOpeningOfPlannedNotesToo) return null;
            if (_diminishedFifthSilentRefused && DiminishedFifthFallsSilent(st, local, col, pitch, length)) return "diminished-fifth-falls-silent";
            if ((_openingChordOnItsRoot || _openingConsonantCrotchets > 0 || _openingSixthRefusedShare > 0 || _openingPassingRefusedShare > 0)
                && _columns[col].Start < Math.Max(8, _openingConsonantCrotchets) * Crotchet && VoicesBeginTogether(st) >= 3)
                return OpeningRefusal(st, local, col, pitch, length);
            return null;
        }

        // ── the other form straight after ──

        private bool OtherFormStraightAfter(PhaseState st, int local, int col, int pitch, long length)
        {
            if (_chromaticPairLows.Count == 0) return false;
            var others = RentOthers();
            try
            {
                // The notes that sound up to this one's attack, and those it is struck against.
                if (col > 0)
                {
                    SoundingOthers(st, local, col - 1, others);
                    foreach (var o in others) if (TwoFormsOfOneDegree(pitch, o.Pitch)) return true;
                }
                // The notes struck while it sounds, and at its end.
                long end = _columns[col].Start + length;
                for (int u = col; u < _columns.Length && _columns[u].Start <= end; u++)
                {
                    SoundingOthers(st, local, u, others);
                    foreach (var o in others) if (o.AttacksHere && TwoFormsOfOneDegree(pitch, o.Pitch)) return true;
                }
                return false;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>Whether the two pitches are the two forms of one degree of the mode (B flat
        /// and B natural), in any octave. A note sharpened at a cadence (C sharp beside C) is
        /// not: its natural form is the mode's own and the sharpened one is not.</summary>
        private bool TwoFormsOfOneDegree(int a, int b)
        {
            int pa = PcOf(a), pb = PcOf(b), low;
            if (pb == (pa + 1) % 12) low = pa; else if (pa == (pb + 1) % 12) low = pb; else return false;
            return _chromaticPairLows.Contains(low) && !(_req.Mode.IsInMode(low) && !_req.Mode.IsInMode(low + 1));
        }

        // ── the fifth of a diminished triad falls silent ──

        private bool DiminishedFifthFallsSilent(PhaseState st, int local, int col, int pitch, long length)
        {
            int slot = st.Voices[local];
            long end = _columns[col].Start + length;
            var others = RentOthers();
            try
            {
                for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                {
                    SoundingOthers(st, local, u, others);
                    int mask = 1 << PcOf(pitch);
                    foreach (var o in others) mask |= 1 << PcOf(o.Pitch);
                    int root = DiminishedRoot(mask);
                    if (root < 0) continue;
                    int fifth = (root + 6) % 12;
                    long rootEnds = PcOf(pitch) == root ? end : long.MinValue;
                    foreach (var o in others) if (PcOf(o.Pitch) == root) rootEnds = Math.Max(rootEnds, EndOf(o, u));
                    long next = u + 1 < _columns.Length ? _columns[u + 1].Start : long.MaxValue;
                    if (PcOf(pitch) == fifth && end <= next && rootEnds > end && FallsSilentAt(slot, col, end)) return true;
                    foreach (var o in others)
                    {
                        if (PcOf(o.Pitch) != fifth) continue;
                        long ends = EndOf(o, u);
                        if (ends > next || rootEnds <= ends) continue;
                        if (o.IsFree ? FallsSilentAt(o.FreeSlotOrFixed, SoundingStartOf(o.FreeSlotOrFixed, u), ends)
                                     : FixedSilentAt(o.FreeSlotOrFixed, ends)) return true;
                    }
                }
                return false;
            }
            finally { ReturnOthers(others); }

            long EndOf(Other o, int at)
            {
                if (!o.IsFree) return FixedNoteEnd(o.FreeSlotOrFixed, at);
                int from = SoundingStartOf(o.FreeSlotOrFixed, at);
                return _columns[from].Start + SlotLength(o.FreeSlotOrFixed, from);
            }
            bool FixedSilentAt(int f, long moment)
            {
                int at = ColumnAtOrAfter(moment);
                return at >= _columns.Length || _columns[at].Start != moment || _fixedPitch[f][at] is null;
            }
        }

        /// <summary>Whether a free voice has no note at the moment its note that began at
        /// <paramref name="from"/> ends.</summary>
        private bool FallsSilentAt(int slot, int from, long moment)
        {
            int next = NextWork(slot, from).Col;
            return next >= _columns.Length || _columns[next].Start > moment;
        }

        // ── the opening ──

        /// <summary>How many voices have a note at the piece's first moment.</summary>
        private int VoicesBeginTogether(PhaseState st)
        {
            int n = 0;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][0] is not null) n++;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (NextWork(v, -1).Col == 0) n++;
            return n;
        }

        // C190 FIRST AMENDMENT (2026-12-22). The opening rule's fourth part (in 91% of the pieces
        // no dissonance stands between the minims of the first two bars) also judged a generated
        // voice's held note against the GIVEN melody's own crotchet off the minims. A melody that
        // begins D, C, D in crotchet, crotchet, minim strikes its C under whatever the others
        // hold, so no generated voice could hold its first note: each had to leave it with the
        // melody, and ruling C197 (four voices do not all move at once on beat 2 or 4) then left
        // no note at all: 1 piece of 8 written in ReturnsAndCrotchetPairsTests, 8 of 8 with C197
        // off, every one of those with all four voices moving at once on beat 2 of bar 1 or on
        // beat 4 of bar 2. The melody's
        // note is the user's and cannot give way, and the chant-passing rule (C159, C162) already
        // says which of its notes may be struck dissonant under a held note. So: under a note held
        // from before, such a note of the given melody (a crotchet or shorter off the minims,
        // come to and left by step, as a passing note or a lower neighbour) is not judged by the
        // opening rule, for as long as it sounds. A generated voice that strikes with it is judged
        // against it as before. 8 of 8 written, C197 on.

        /// <summary>MEASUREMENT SWITCH, normally false: the opening rule judges a held note
        /// against the given melody's passing note too, as before C190's first amendment.</summary>
        internal static bool ProbeOpeningJudgesTheGivenPassingNote;

        /// <summary>Whether the note sounding at column <paramref name="u"/> is the given melody's,
        /// was struck after column <paramref name="col"/> off the minims, and is one the
        /// chant-passing rule licenses under a held note (a passing note or a lower neighbour).
        /// The search's columns lie closer than a crotchet, so the note is found at every column
        /// it sounds at, not only where it is struck.</summary>
        private bool GivenPassingNoteStruckAfter(Other o, int col, int u)
        {
            if (o.IsFree || !_req.FixedVoices[o.FreeSlotOrFixed].UserNotes) return false;
            int f = o.FreeSlotOrFixed, struck = u;
            while (struck > col && !_fixedAttacksHere[f][struck]) struck--;
            return struck > col && _columns[struck].Start % (2 * Crotchet) != 0
                && GivenStrikeLicensedAsPassing(f, struck, o.Pitch);
        }

        private string? OpeningRefusal(PhaseState st, int local, int col, int pitch, long length)
        {
            int slot = st.Voices[local];
            long end = _columns[col].Start + length;
            bool noSixths = CadenceRoll(_req.Seed, 1200007) < _openingSixthRefusedShare;
            bool noPassing = CadenceRoll(_req.Seed, 1300021) < _openingPassingRefusedShare;
            var others = RentOthers();
            try
            {
                for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                {
                    long at = _columns[u].Start;
                    if (at >= Math.Max(8, _openingConsonantCrotchets) * Crotchet) break;
                    SoundingOthers(st, local, u, others);
                    // C190 first amendment: under a note held from before, the given melody's own
                    // quick passing note or lower neighbour off the minims is not judged.
                    if (u > col && !ProbeOpeningJudgesTheGivenPassingNote)
                        for (int i = others.Count - 1; i >= 0; i--)
                            if (GivenPassingNoteStruckAfter(others[i], col, u)) others.RemoveAt(i);
                    if (others.Count == 0) continue;
                    bool lowestKnown = LowestIsKnown(st, slot, u);
                    int lowest = pitch;
                    foreach (var o in others) if (o.Pitch < lowest) lowest = o.Pitch;
                    bool onMinim = (at % (2 * Crotchet) == 0 && at < _openingConsonantCrotchets * Crotchet) || (noPassing && at < 8 * Crotchet);
                    if (onMinim)
                        foreach (var o in others)
                            if (PcOf(pitch - o.Pitch) is 1 or 2 or 10 or 11) return "opening-dissonance";
                    if (!lowestKnown) continue;
                    bool fourth = false, sixth = false, second = false;
                    Judge(PcOf(pitch - lowest));
                    if (lowest == pitch) foreach (var o in others) Judge(PcOf(o.Pitch - lowest));
                    if (onMinim && fourth) return "opening-dissonance";
                    if (at == 0 && _openingChordOnItsRoot && (fourth || sixth)) return "opening-chord-not-on-its-root";
                    if (at == 0 && _openingChordOnItsRoot && EveryVoiceIsKnown(st, slot, u)
                        && PcOf(pitch - lowest) is not (3 or 4 or 7) && others.TrueForAll(o => PcOf(o.Pitch - lowest) is not (3 or 4 or 7))) return "opening-chord-empty";
                    if (noSixths && at < 8 * Crotchet)
                    {
                        // Only a chord that is consonant but for its position, whichever of
                        // its notes is written last; two voices already, for the third to come.
                        foreach (var o in others) Judge(PcOf(o.Pitch - lowest));
                        if (sixth && !fourth && !second) return "opening-chord-with-a-sixth";
                    }

                    void Judge(int above)
                    {
                        if (above is 5 or 6) fourth = true; else if (above is 8 or 9) sixth = true; else if (above is 1 or 2 or 10 or 11) second = true;
                    }
                }
                return null;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>Whether the lowest note at a column is known while this voice is written
        /// there: the lowest voice is this one or is written there, or every voice is.</summary>
        private bool LowestIsKnown(PhaseState st, int slot, int col)
        {
            if (_registerRank[slot] == MaxRegisterRank()) return true;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && _registerRank[v] == MaxRegisterRank() && WrittenPitchAt(st, v, col) is not null) return true;
            return EveryVoiceIsKnown(st, slot, col);
        }

        /// <summary>Whether every voice but this one is written, or known to be silent, at the column.</summary>
        private bool EveryVoiceIsKnown(PhaseState st, int slot, int col)
        {
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && _committed[v] is null && WrittenPitchAt(st, v, col) is null && NextWork(v, -1).Col <= col) return false;
            return true;
        }

        // ── the first note of each voice (ruling C204 thirty-second amendment) ──

        /// <summary>[DESIGNER] What a voice's first note pays on another degree than the one drawn for it: it is
        /// written there only where the degree drawn cannot be sung.</summary>
        private const double OtherFirstNotePrice = 20000;

        /// <summary>What a statement that is its voice's first music weighs against a clash (1) where it begins on
        /// another degree than the one drawn: it goes there only where it would clash.</summary>
        private const double OtherFirstNoteCost = 0.99;

        private int? FirstNoteSought(int slot) => _req.FirstNotes is { } sought && slot < sought.Count ? sought[slot] : null;

        /// <summary>Whether the voice's first note of the piece, if it is at this column, stands on another degree
        /// than the one drawn for it.</summary>
        private bool BeginsOnAnotherDegree(int slot, int col, int pitch)
            => FirstNoteSought(slot) is int sought && PcOf(pitch) != sought && NextWork(slot, -1).Col == col;

        /// <summary>[DESIGNER] What a note pays that sounds while another voice is to come in, and leaves no place
        /// there for the degree drawn for that voice's first note.</summary>
        private const double NoPlaceForAFirstNotePrice = 6000;

        /// <summary>The price of a note of <paramref name="slot"/> sounding from <paramref name="start"/> to
        /// <paramref name="end"/> for each voice that comes in meanwhile, its first note not written yet, whose
        /// drawn degree would stand dissonant against it. A statement's planned notes are kept clear of already.</summary>
        private double NoPlaceForAFirstNote(PhaseState st, int slot, int pitch, long start, long end)
        {
            if (_req.FirstNotes is null) return 0;
            double total = 0;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot || _committed[v] is not null || FirstNoteSought(v) is not int sought) continue;
                int first = NextWork(v, -1).Col;
                if (first <= 0 || first >= _columns.Length || _columns[first].Start < start || _columns[first].Start >= end
                    || _imitationPinnedPitch[v][first] is not null || _pinnedPitch[v][first] is not null || WrittenPitchAt(st, v, first) is not null) continue;
                int lower = _registerRank[v] > _registerRank[slot] ? sought : PcOf(pitch), upper = lower == sought ? PcOf(pitch) : sought;
                bool lowestVoice = Math.Max(_registerRank[v], _registerRank[slot]) == MaxRegisterRank();
                if (PcOf(upper - lower) is 1 or 2 or 6 or 10 or 11 || (lowestVoice && PcOf(upper - lower) == 5)) total += NoPlaceForAFirstNotePrice;
            }
            return total;
        }

        /// <summary>The ranking's amount for the lowest voice's first note on another degree
        /// than the final, the fourth or the fifth, where three or more voices begin
        /// together.</summary>
        private double OpeningLowestVoicePrice(PhaseState st, int slot, int col, int pitch)
            => FirstNoteSought(slot) is null && _openingLowestPrice > 0 && col == 0 && _registerRank[slot] == MaxRegisterRank() && VoicesBeginTogether(st) >= 3
                ? _openingLowestPrice * (PcOf(pitch - _req.Mode.Finalis) switch { 0 => 0, 7 => _openingLowestFifthShare, 5 => _openingLowestFourthShare, _ => 1 }) : 0;
    }
}
