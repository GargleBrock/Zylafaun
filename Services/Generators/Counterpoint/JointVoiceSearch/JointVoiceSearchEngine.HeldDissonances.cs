using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C191 (2026-12-19), his finding in "Aeolian seed 4, new opening", measure 3: what
    // stands around a note held over a semibreve's beginning that is dissonant there with a note
    // struck there and falls a step (a held dissonance), and the bar after it. Five rules: the
    // other voices sound two note names at least, a doubling of the held note's own name not
    // counted; no two of them on one pitch; the note fallen
    // to does not go straight back up after a crotchet; no semibreve from the third bar on begins
    // with every voice on one note name; no other voice sounds the held note's own name where it is
    // dissonant with the lowest voice (first amendment). Second amendment, his finding in "Aeolian seed 4,
    // held dissonances", measure 12: two rules for a dissonance STRUCK AGAIN there, a note that repeats the
    // voice's note before it on the semibreve's beginning and is dissonant with the lowest voice or with a
    // note struck there: no other voice sounds the note a step below it, which it falls to; it lasts a minim
    // at least. Third amendment, his finding in the same piece, measure 108: these two hold on the
    // semibreve's second minim (the bar's third beat) as well. A note a plan or the user fixes is not judged.
    public sealed partial class JointVoiceSearchEngine
    {
        // The style's values (SonorityProfile, "Suspensions and their resolution").
        private bool _heldAgainstOneNameRefused, _heldStraightBackRefused, _oneNoteNameRefused, _heldDoubledRefused;
        private double _heldOthersOnOnePitchRefusedShare;
        private bool _restruckResolutionSoundingRefused, _restruckUnderAMinimRefused;

        /// <summary>The least number of voices sounding at which the other voices are refused one
        /// pitch (Palestrina with three voices sounding: 15 of 4,737). Against one note name in
        /// several octaves the rule is asked with four or more: with three he writes it at 387 of
        /// 4,737. Not per thread; the test program's "heldleast=".</summary>
        internal static int HeldDissonanceLeastVoices = 3;

        /// <summary>Whether a note a plan fixes is judged as well. Not per thread; the test
        /// program's "heldplanned=".</summary>
        internal static bool ProbeHeldDissonanceJudgesPlannedNotes;

        /// <summary>Whether a dissonance struck again is judged on the semibreve's first minim
        /// only, as before the third amendment. Not per thread; the test program's "againbeat3=0".</summary>
        internal static bool ProbeRestruckDissonanceOnTheFirstMinimOnly;

        private void ReadHeldDissonances(Func<string, double?, double> value)
        {
            var style = _req.SonorityProfile;
            bool YesNo(string name, bool? own) => value(name, own == true ? 1 : 0) > 0;
            _heldAgainstOneNameRefused = YesNo(nameof(SonorityProfile.HeldDissonanceAgainstOneNoteNameRefused), style?.HeldDissonanceAgainstOneNoteNameRefused);
            _heldOthersOnOnePitchRefusedShare = value(nameof(SonorityProfile.HeldDissonanceOthersOnOnePitchRefusedShare), style?.HeldDissonanceOthersOnOnePitchRefusedShare);
            _heldStraightBackRefused = YesNo(nameof(SonorityProfile.HeldDissonanceStraightBackRefused), style?.HeldDissonanceStraightBackRefused);
            _oneNoteNameRefused = YesNo(nameof(SonorityProfile.EveryVoiceOnOneNoteNameRefused), style?.EveryVoiceOnOneNoteNameRefused);
            _heldDoubledRefused = YesNo(nameof(SonorityProfile.HeldDissonanceDoubledRefused), style?.HeldDissonanceDoubledRefused);
            _restruckResolutionSoundingRefused = YesNo(nameof(SonorityProfile.RestruckDissonanceResolutionSoundingRefused), style?.RestruckDissonanceResolutionSoundingRefused);
            _restruckUnderAMinimRefused = YesNo(nameof(SonorityProfile.RestruckDissonanceUnderAMinimRefused), style?.RestruckDissonanceUnderAMinimRefused);
        }

        /// <summary>The refusal's name where the note breaks one of the seven rules against what
        /// is written; null where it breaks none.</summary>
        private string? HeldDissonanceRefusal(PhaseState st, int local, int col, int pitch, long length, bool planned)
        {
            if (planned && !ProbeHeldDissonanceJudgesPlannedNotes) return null;
            if (_heldStraightBackRefused && GoesStraightBackTo(st, local, col, pitch)) return "held-dissonance-straight-back";
            if (!_heldAgainstOneNameRefused && _heldOthersOnOnePitchRefusedShare <= 0 && !_heldStraightBackRefused && !_oneNoteNameRefused && !_heldDoubledRefused
                && !_restruckResolutionSoundingRefused && !_restruckUnderAMinimRefused) return null;

            int slot = st.Voices[local];
            long end = _columns[col].Start + length;
            bool secondMinimToo = (_restruckResolutionSoundingRefused || _restruckUnderAMinimRefused) && !ProbeRestruckDissonanceOnTheFirstMinimOnly;
            var others = RentOthers();
            try
            {
                for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                {
                    // The first five rules are asked on the semibreve's first minim, the two for a
                    // dissonance struck again on both.
                    bool semibreve = OnSemibreveOnset(u);
                    if (!semibreve && !(secondMinimToo && _columns[u].Start % (2 * Crotchet) == 0)) continue;
                    SoundingOthers(st, local, u, others);
                    if (others.Count == 0) continue;
                    long at = _columns[u].Start;
                    bool everyVoice = EveryVoiceIsWrittenAt(st, slot, at);

                    if (_oneNoteNameRefused && semibreve && everyVoice && others.Count >= 3 && at >= 8 * Crotchet
                        && _columns[u].GivenIndex < _givenCount - 1
                        && others.TrueForAll(o => PcOf(o.Pitch) == PcOf(pitch))) return "every-voice-on-one-note-name";

                    // Which notes are held dissonances here: this one, or another voice's.
                    bool lowestKnown = everyVoice || LowestIsKnown(st, slot, u);
                    int lowest = pitch;
                    foreach (var o in others) lowest = Math.Min(lowest, o.Pitch);
                    bool struckHere = u == col;
                    if (semibreve && !struckHere)
                    {
                        bool dissonant = false;
                        foreach (var o in others) if (o.AttacksHere && Dissonant(pitch, o.Pitch)) dissonant = true;
                        if (dissonant && OthersRefusal(-1) is string own) return own;
                    }
                    for (int h = 0; h < others.Count && semibreve; h++)
                    {
                        var held = others[h];
                        if (held.AttacksHere || (held.Next is int next && held.Pitch - next is not (1 or 2))) continue;
                        bool dissonant = struckHere && Dissonant(held.Pitch, pitch);
                        for (int o = 0; o < others.Count && !dissonant; o++)
                            dissonant = others[o].AttacksHere && Dissonant(held.Pitch, others[o].Pitch);
                        if (!dissonant) continue;
                        if (OthersRefusal(h) is string theirs) return theirs;
                        if (_heldStraightBackRefused && struckHere && held.IsFree && GoesStraightBack(st, held.FreeSlotOrFixed, u)) return "held-dissonance-straight-back";
                    }

                    // Second amendment: a dissonance struck again here, by this note or by another voice's.
                    if ((_restruckResolutionSoundingRefused || _restruckUnderAMinimRefused) && others.Count + 1 >= HeldDissonanceLeastVoices)
                    {
                        if (struckHere && ContiguousWithPrev(slot, col) && StandingPitch(st, slot, PrevStartOf(slot, col)) == pitch
                            && StruckAgainRefusal(-1, length, null) is string ownAgain) return ownAgain;
                        for (int a = 0; a < others.Count; a++)
                        {
                            var again = others[a];
                            if (!again.AttacksHere || !again.IsFree || again.Prev != again.Pitch || !ContiguousWithPrev(again.FreeSlotOrFixed, u)) continue;
                            if (StruckAgainRefusal(a, SlotLength(again.FreeSlotOrFixed, u), again.Next) is string theirsAgain) return theirsAgain;
                        }
                    }

                    // The note struck again (-1: the note judged), how long it lasts, and the note after it
                    // (null: not written yet; then either note a step below counts as the one it falls to).
                    string? StruckAgainRefusal(int index, long lasts, int? next)
                    {
                        int again = index < 0 ? pitch : others[index].Pitch;
                        if (next is int after && again - after is not (1 or 2)) return null;
                        bool dissonant = (lowestKnown && again != lowest && Dissonant(again, lowest)) || (struckHere && index >= 0 && Dissonant(again, pitch));
                        for (int a = 0; a < others.Count && !dissonant; a++)
                            dissonant = a != index && others[a].AttacksHere && Dissonant(again, others[a].Pitch);
                        if (!dissonant) return null;
                        if (_restruckUnderAMinimRefused && lasts < 2 * Crotchet) return "restruck-dissonance-under-a-minim";
                        if (!_restruckResolutionSoundingRefused) return null;
                        for (int a = 0; a <= others.Count; a++)
                        {
                            if (a == index || (a == others.Count && index < 0)) continue;
                            int name = PcOf(a == others.Count ? pitch : others[a].Pitch);
                            if (next is int fallenTo ? name == PcOf(fallenTo) : name == PcOf(again - 1) || name == PcOf(again - 2)) return "restruck-dissonance-resolution-sounding";
                        }
                        return null;
                    }

                    bool Dissonant(int a, int b) => (Math.Abs(a - b) % 12) switch
                    {
                        1 or 2 or 6 or 10 or 11 => true,
                        5 => lowestKnown && Math.Min(a, b) == lowest,
                        _ => false,
                    };

                    // The voices beside the held note (-1: the note judged is the held one).
                    string? OthersRefusal(int heldIndex)
                    {
                        if (others.Count + 1 < HeldDissonanceLeastVoices) return null;
                        int names = 0; bool pair = false;
                        for (int a = 0; a <= others.Count; a++)
                        {
                            if (a == heldIndex || (a == others.Count && heldIndex < 0)) continue;
                            int p = a == others.Count ? pitch : others[a].Pitch;
                            names |= 1 << PcOf(p);
                            for (int b = a + 1; b <= others.Count; b++)
                            {
                                if (b == heldIndex || (b == others.Count && heldIndex < 0)) continue;
                                if ((b == others.Count ? pitch : others[b].Pitch) == p) pair = true;
                            }
                        }
                        int heldPitch = heldIndex < 0 ? pitch : others[heldIndex].Pitch, heldName = 1 << PcOf(heldPitch);
                        if (_heldDoubledRefused && (names & heldName) != 0 && lowestKnown && Dissonant(heldPitch, lowest)) return "held-dissonance-doubled";
                        // A voice that doubles the held note's own name adds nothing against it.
                        names &= ~heldName;
                        if (_heldAgainstOneNameRefused && everyVoice && others.Count >= 3 && (names & (names - 1)) == 0) return "held-dissonance-against-one-note-name";
                        if (pair && _heldOthersOnOnePitchRefusedShare > 0
                            && CadenceRoll(_req.Seed, 1400053 + _columns[u].GivenIndex) < _heldOthersOnOnePitchRefusedShare) return "held-dissonance-others-on-one-pitch";
                        return null;
                    }
                }
                return null;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>The same for a note already written that the next bar's rhythm holds on to
        /// <paramref name="end"/>.</summary>
        private string? HeldOnRefusal(PhaseState st, int local, int holderCol, int pitch, long end)
        {
            int slot = st.Voices[local];
            bool planned = (PinActive(slot, holderCol, out int plannedTone) && plannedTone == pitch)
                || (ImitationPinActive(slot, holderCol, out int soggettoTone) && soggettoTone == pitch);
            long length = end - _columns[holderCol].Start;
            return HeldDissonanceRefusal(st, local, holderCol, pitch, length, planned)
                // Ruling C192: another voice goes back to the pitch while it is held on.
                ?? (_returnToAHeldPitchRefused && (planned ? !ProbePlannedNoteHeldUnderAGivenReturnAllowed && HeldUnderAReturn(st, local, holderCol, pitch, length, givenVoicesOnly: true) : HeldUnderAReturn(st, local, holderCol, pitch, length, givenVoicesOnly: false)) ? "return-to-a-held-pitch" : null)
                // Ruling C193: four pitches step by step while it is held on.
                ?? (!planned && FourCloseHeldOn(st, local, holderCol, pitch, length) ? "four-pitches-step-by-step" : null)
                // Ruling C156 fourteenth amendment (2026-12-25): a diminished triad formed while it is held on.
                ?? (_diminishedAdmitted && !planned ? DiminishedWhileHeldOn(st, local, holderCol, pitch, end) : null);
        }

        /// <summary>The two rules on where a diminished triad may stand (ruling C156, seventh
        /// amendment), asked again of a note the next bar's rhythm holds on: at its own length
        /// the note formed none, or one it was allowed.</summary>
        private string? DiminishedWhileHeldOn(PhaseState st, int local, int holderCol, int pitch, long end)
        {
            ReadDiminishedSpan(st, local, holderCol, end);
            return DiminishedFormedRefusal(st, local, holderCol, pitch, end);
        }

        /// <summary>Whether every voice but this one is written at the moment: its note there or
        /// its rest there is known.</summary>
        private bool EveryVoiceIsWrittenAt(PhaseState st, int slot, long moment)
        {
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && !IsWrittenAt(st, v, moment)) return false;
            return true;
        }

        /// <summary>Whether a note of <paramref name="pitch"/> at the column goes back to the
        /// pitch of a held dissonance that fell a step onto a note of a crotchet or less.</summary>
        private bool GoesStraightBackTo(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            int fell = PrevStartOf(slot, col);
            if (fell <= 0 || !ContiguousWithPrev(slot, col) || SlotLength(slot, fell) > Crotchet) return false;
            int from = PrevStartOf(slot, fell);
            if (from < 0 || !ContiguousWithPrev(slot, fell)) return false;
            if (StandingPitch(st, slot, from) is not int held || held != pitch) return false;
            if (StandingPitch(st, slot, fell) is not int below || held - below is not (1 or 2)) return false;
            // The semibreve's beginning the note was held over, and what was struck there.
            long fellAt = _columns[fell].Start, bar = 4 * Crotchet, strong = (fellAt - 1) / bar * bar;
            if (_columns[from].Start >= strong) return false;
            int u = ColumnAtOrAfter(strong);
            if (u >= _columns.Length || _columns[u].Start != strong) return false;
            var others = RentOthers();
            try
            {
                SoundingOthers(st, local, u, others);
                int lowest = held;
                foreach (var o in others) lowest = Math.Min(lowest, o.Pitch);
                foreach (var o in others)
                    if (o.AttacksHere && ((Math.Abs(o.Pitch - held) % 12) is 1 or 2 or 6 or 10 or 11
                        || (Math.Abs(o.Pitch - held) % 12 == 5 && Math.Min(o.Pitch, held) == lowest))) return true;
                return false;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>Whether the note a written voice holds over the column falls a step onto a
        /// note of a crotchet or less and then goes back to its pitch.</summary>
        private bool GoesStraightBack(PhaseState st, int v, int col)
        {
            int from = SoundingStartOf(v, col), fell = NextStartOf(v, col);
            if (from < 0 || fell >= _columns.Length || !ContiguousWithPrev(v, fell) || SlotLength(v, fell) > Crotchet) return false;
            int back = NextStartOf(v, fell);
            return back < _columns.Length && ContiguousWithPrev(v, back)
                && StandingPitch(st, v, from) is int held && StandingPitch(st, v, fell) is int below && held - below is 1 or 2
                && StandingPitch(st, v, back) == held;
        }
    }
}
