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

        /// <summary>The ranking's amount for the lowest voice's first note on another degree
        /// than the final, the fourth or the fifth, where three or more voices begin
        /// together.</summary>
        private double OpeningLowestVoicePrice(PhaseState st, int slot, int col, int pitch)
            => _openingLowestPrice > 0 && col == 0 && _registerRank[slot] == MaxRegisterRank() && VoicesBeginTogether(st) >= 3
                ? _openingLowestPrice * (PcOf(pitch - _req.Mode.Finalis) switch { 0 => 0, 7 => _openingLowestFifthShare, 5 => _openingLowestFourthShare, _ => 1 }) : 0;
    }
}
