using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C188 eleventh amendment (2026-12-16): a finished search's struck notes turned into
    // notes held over a cadence's arrival, at fitted shares. Only where the request holds a
    // cadence formula ("Cadence formula share" above 0); else nothing here runs.
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>The share of the places found in the finished music where a voice strikes the
        /// fifth again at the arrival that are written as one held note. Fitted to Palestrina's
        /// held fifths (20.5 in 100 cadences). Not per thread; the test program's "after5=".</summary>
        internal static double FifthHeldAfterTheSearchShare = 0.45;
        /// <summary>The share of the places where a voice falls from the fourth to the third at the
        /// arrival at which the fourth is held a minim longer. Fitted to Palestrina's held fourths
        /// (15.2 in 100 cadences). Not per thread; the test program's "after4=".</summary>
        internal static double FourthHeldAfterTheSearchShare = 1.0;

        /// <summary>The same where the third takes the place of the voice's next note, which is left
        /// out ("afternext=").</summary>
        internal static double FourthInTheNextNotesPlaceShare = 1.0;
        /// <summary>The share of the held fourths beside which the other voice, where it can, strikes
        /// the sixth and falls to the fifth with it ("after6=").</summary>
        internal static double SixthBesideTheHeldFourthShare = 1.0;
        /// <summary>The share of the places where a voice left the fifth at the arrival at which it
        /// strikes the fifth again ("kept5=").</summary>
        internal static double FifthKeptAfterTheSearchShare = 1.0;

        /// <summary>Holds notes over the arrivals of the finished music. The search's own state is
        /// changed, so the notes' lengths, roles and annotations are read from it as for any other
        /// note.</summary>
        private void HoldNotesOverArrivals()
        {
            // The shares above are fitted to Palestrina and act on his formulas alone; a style with its
            // own formulas names its own two (C204 thirtieth amendment).
            var fitting = _req.FormulaFitting;
            double fifthHeld = fitting?.FifthHeldAfterTheSearchShare ?? FifthHeldAfterTheSearchShare,
                fourthHeld = fitting?.FourthHeldAfterTheSearchShare ?? FourthHeldAfterTheSearchShare;
            if (_formulaPhrase is null || !HeldOverTheArrivalAllowed || (fifthHeld <= 0 && fourthHeld <= 0)) return;
            var style = new RuleCheckStyle(_lowestParser, _sonority, _req.SonorityProfile, _req.MelodicProfile,
                _req.Weights.Refused, _weakMinimRules);

            // The voices highest first, as the rule check reads them; Slot = -1 for a given voice.
            var lines = new List<(int Slot, IReadOnlyList<ScoreNote> Notes)>();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (_committed[v] is not null && _dyn[v] && NotesOf(v) is { Count: > 0 } own) lines.Add((v, own));
            foreach (var given in _req.FixedVoices)
                if (given.Sounding && given.Events.Count > 0)
                    lines.Add((-1, given.Events.Select(e => new ScoreNote(e.StartChronons, e.LengthChronons, e.Pitch)).ToList()));
            lines = lines.OrderByDescending(l => l.Notes.Select(n => n.Pitch).OrderBy(p => p).ElementAt(l.Notes.Count / 2)).ToList();

            var arrivals = new List<(long, int)>();
            for (int g = 0; g < _givenCount; g++)
                if (_givenIsPhraseLast[g]) arrivals.Add((_columns[_firstColumnOfGiven[g]].Start, _req.FixedVoices[0].Events[g].Pitch));
            if (arrivals.Count == 0) return;
            var score = new FinishedScore(lines.Select(l => l.Notes).ToList(), _req.Mode, arrivals);

            if (fitting is null) foreach (var left in HeldNotesAtCadences.FindFifthsLeft(score.Voices, _req.Mode))
            {
                int at = ColumnAt(left.Arrival);
                if (at < 0 || left.Changes.Any(c => lines[c.Voice].Slot < 0)) continue;
                int bar = _columns[at].GivenIndex;
                // The second way of one place, after the first was taken.
                if (left.Changes.Any(c => { var l = score.Voices[c.Voice]; int k = SoundingIndexAt(l, left.Arrival); return k > 0 && l[k].Pitch == l[k - 1].Pitch; })) continue;
                string outcome;
                if (LineEndingClosePlanner.Roll(_req.Seed, bar, lines[left.Changes[0].Voice].Slot, 0x1890) >= FifthKeptAfterTheSearchShare) outcome = "not drawn";
                else if (left.Changes.Any(c => ColumnAt(c.Start) < 0 || ImitationPinActive(lines[c.Voice].Slot, ColumnAt(c.Start), out _))) outcome = "a note of the soggetto";
                else if (left.Changes.Any(c => PinActive(lines[c.Voice].Slot, ColumnAt(c.Start), out _) || (left.Changes.Count == 1 && AFormulaAsksAnother(lines[c.Voice].Slot, c.Start, c.Pitch)))) outcome = "a note a plan asks for";
                else if (left.Changes.Any(c => SetByTheUser(lines[c.Voice].Slot, c.Start))) outcome = "a note the user set";
                else if (left.Changes.Any(c => c.Pitch < _req.FreeSlots[lines[c.Voice].Slot].Window.Lowest || c.Pitch > _req.FreeSlots[lines[c.Voice].Slot].Window.Highest)) outcome = "outside the voice's range";
                else if (HeldNotesAtCadences.FifthKeptRefused(score, left, style) is { } rule) outcome = "refused, " + rule;
                else
                {
                    outcome = "KEPT";
                    foreach (var (voice, start, pitch) in left.Changes) _committed[lines[voice].Slot]![ColumnAt(start)] = pitch;
                    score = score with { Voices = HeldNotesAtCadences.WithTheFifthKept(score.Voices, left) };
                }
                ProbeHeldOverTheArrival?.Invoke($"AFTER THE SEARCH, the fifth left for {left.What}: {outcome}");
            }

            foreach (var found in HeldNotesAtCadences.Find(score.Voices, _req.Mode, everyKind: fitting is not null))
            {
                int slot = lines[found.Voice].Slot;
                string what = found.Kind switch
                {
                    HeldNoteKind.FifthStruckAgain => "the fifth struck again",
                    HeldNoteKind.FourthFallsToTheThird => "the fourth falling to the third",
                    _ => "the fourth falling to the third, in the place of the next note",
                };
                if (slot < 0) continue;
                // An earlier change in this voice moves the count of its notes.
                var line = score.Voices[found.Voice];
                int index = -1;
                for (int i = 0; i + 1 < line.Count; i++)
                    if (line[i + 1].Start == found.Arrival && line[i].Start + line[i].Length == found.Arrival) index = i;
                if (index < 0) continue;
                var place = found with { NoteIndex = index };

                double share = found.Kind switch
                {
                    HeldNoteKind.FifthStruckAgain => fifthHeld,
                    HeldNoteKind.FourthFallsToTheThird => fourthHeld,
                    _ => fitting is null ? FourthInTheNextNotesPlaceShare : fourthHeld,
                };
                int before = ColumnAt(line[index].Start), at = ColumnAt(found.Arrival);
                string outcome;
                if (before < 0 || at < 0) outcome = "no column";
                else if (LineEndingClosePlanner.Roll(_req.Seed, _columns[at].GivenIndex, slot, 0x188E) >= share) outcome = "not drawn";
                else if (ImitationPinActive(slot, before, out _) || ImitationPinActive(slot, at, out _)) outcome = "a note of the soggetto";
                else if (SetByTheUser(slot, line[index].Start) || SetByTheUser(slot, found.Arrival)) outcome = "a note the user set";
                else if (found.Kind == HeldNoteKind.FourthFallsInTheNextNotesPlace
                    && (ColumnAt(line[index + 2].Start) is var next && (next < 0 || ImitationPinActive(slot, next, out _) || PinActive(slot, next, out _))
                        || SetByTheUser(slot, line[index + 2].Start))) outcome = "a plan or the user fixed the next note";
                else if (HeldNotesAtCadences.RuleBroken(score, place, style) is { } rule) outcome = "refused, " + rule;
                else if (!HoldInTheState(slot, before, at, found.Kind)) outcome = "the note cannot be lengthened there";
                else
                {
                    outcome = "HELD";
                    score = score with { Voices = HeldNotesAtCadences.WithTheNoteHeld(score.Voices, place) };
                }
                ProbeHeldOverTheArrival?.Invoke($"AFTER THE SEARCH, {what}: {outcome}");
            }

            if (fitting is null) foreach (var (voice, _, arrival, sixth) in HeldNotesAtCadences.FindSixths(score.Voices, _req.Mode))
            {
                int slot = lines[voice].Slot, at = ColumnAt(arrival), index = -1;
                for (int i = 0; i < score.Voices[voice].Count; i++) if (score.Voices[voice][i].Start == arrival) index = i;
                if (slot < 0 || at < 0 || index < 0) continue;
                string outcome;
                if (LineEndingClosePlanner.Roll(_req.Seed, _columns[at].GivenIndex, slot, 0x188F) >= SixthBesideTheHeldFourthShare) outcome = "not drawn";
                else if (sixth > _req.FreeSlots[slot].Window.Highest) outcome = "above the voice's range";
                else if (ImitationPinActive(slot, at, out _)) outcome = "a note of the soggetto";
                else if (SetByTheUser(slot, arrival)) outcome = "a note the user set";
                else if (HeldNotesAtCadences.SixthRefused(score, voice, index, sixth, style) is { } rule) outcome = "refused, " + rule;
                else if (!SixthInTheState(slot, at, sixth)) outcome = "the note cannot be divided there";
                else
                {
                    outcome = "STRUCK";
                    score = score with { Voices = HeldNotesAtCadences.WithTheSixth(score.Voices, voice, index, sixth) };
                }
                ProbeHeldOverTheArrival?.Invoke($"AFTER THE SEARCH, the sixth beside the held fourth: {outcome}");
            }
        }

        /// <summary>Writes the sixth for the arrival's first minim and the fifth after it; false,
        /// with the state as it was, where the lengths read back are not the ones meant.</summary>
        private bool SixthInTheState(int slot, int at, int sixth)
        {
            const long minim = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            var sung = _committed[slot]!;
            int later = ColumnAt(_columns[at].Start + minim);
            if (later < 0 || _startsHere[slot][later]) return false;
            long length = SlotLength(slot, at);
            int? fifth = sung[at], stood = sung[later];
            bool ranPast = _slotRunsPast[slot][at], laterRanPast = _slotRunsPast[slot][later], laterStrong = _slotIsStrong[slot][later];
            int laterIndex = _slotSubdivIndex[slot][later], laterCount = _slotSubdivCount[slot][later];
            SetStart(slot, later, true);
            sung[at] = sixth;
            sung[later] = fifth;
            _slotRunsPast[slot][later] = ranPast;
            _slotRunsPast[slot][at] = false;
            _slotIsStrong[slot][later] = true;
            _slotSubdivIndex[slot][later] = 2;
            _slotSubdivCount[slot][later] = 4;
            if (SlotLength(slot, at) == minim && SlotLength(slot, later) == length - minim) return true;
            SetStart(slot, later, false);
            sung[at] = fifth;
            sung[later] = stood;
            _slotRunsPast[slot][at] = ranPast;
            _slotRunsPast[slot][later] = laterRanPast;
            _slotIsStrong[slot][later] = laterStrong;
            _slotSubdivIndex[slot][later] = laterIndex;
            _slotSubdivCount[slot][later] = laterCount;
            return false;
        }

        /// <summary>Whether a formula's part that still stands asks this voice for another note
        /// name at the moment.</summary>
        private bool AFormulaAsksAnother(int slot, long moment, int pitch)
        {
            if (_requiredTones?[slot] is not { } spans) return false;
            foreach (var rt in spans)
                if (rt.Start <= moment && rt.End > moment && !_planAbandoned[slot][rt.Zone] && !ToneAllows(rt, pitch)) return true;
            return false;
        }

        private static int SoundingIndexAt(IReadOnlyList<ScoreNote> line, long time)
        {
            for (int i = 0; i < line.Count && line[i].Start <= time; i++)
                if (line[i].Start + line[i].Length > time) return i;
            return -1;
        }

        private bool SetByTheUser(int slot, long start)
            => _req.Kept is { } kept && slot < kept.Voices.Count && kept.Voices[slot]?.FixedStarts is { } fixedStarts
               && fixedStarts.Contains(start);

        private List<ScoreNote> NotesOf(int slot)
        {
            var notes = new List<ScoreNote>();
            for (int o = 0; o < _columns.Length; o++)
                if (_startsHere[slot][o] && _committed[slot]![o] is int pitch)
                    notes.Add(new ScoreNote(_columns[o].Start, SlotLength(slot, o), pitch));
            return notes;
        }

        /// <summary>Writes the held note into the search's state; false, with the state as it
        /// was, where the lengths read back are not the ones meant.</summary>
        private bool HoldInTheState(int slot, int before, int at, HeldNoteKind kind)
        {
            const long minim = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            var sung = _committed[slot]!;
            long beforeLength = SlotLength(slot, before), atLength = SlotLength(slot, at);
            bool ranPast = _slotRunsPast[slot][before];
            int? struck = sung[at];

            if (kind == HeldNoteKind.FifthStruckAgain)
            {
                SetStart(slot, at, false);
                sung[at] = null;
                _slotRunsPast[slot][before] = true;
                if (SlotLength(slot, before) == beforeLength + atLength) return true;
                _slotRunsPast[slot][before] = ranPast;
                sung[at] = struck;
                SetStart(slot, at, true);
                return false;
            }

            // The fourth: the third is struck at the measure's second minim, as a new note, or in
            // the place of the note that stood there.
            bool replaces = kind == HeldNoteKind.FourthFallsInTheNextNotesPlace;
            int later = ColumnAt(_columns[at].Start + minim);
            if (later < 0 || _startsHere[slot][later] != replaces) return false;
            int? stood = sung[later];
            bool laterRanPast = _slotRunsPast[slot][later], laterStrong = _slotIsStrong[slot][later];
            int laterIndex = _slotSubdivIndex[slot][later], laterCount = _slotSubdivCount[slot][later];
            long laterLength = replaces ? SlotLength(slot, later) : atLength - minim;
            SetStart(slot, at, false);
            sung[at] = null;
            _slotRunsPast[slot][before] = true;
            sung[later] = struck;
            if (!replaces)
            {
                SetStart(slot, later, true);
                _slotRunsPast[slot][later] = _slotRunsPast[slot][at];
                _slotIsStrong[slot][later] = true;
                _slotSubdivIndex[slot][later] = 2;
                _slotSubdivCount[slot][later] = 4;
            }
            if (SlotLength(slot, before) == beforeLength + minim && SlotLength(slot, later) == laterLength) return true;

            if (!replaces) SetStart(slot, later, false);
            sung[later] = stood;
            _slotRunsPast[slot][later] = laterRanPast;
            _slotIsStrong[slot][later] = laterStrong;
            _slotSubdivIndex[slot][later] = laterIndex;
            _slotSubdivCount[slot][later] = laterCount;
            _slotRunsPast[slot][before] = ranPast;
            sung[at] = struck;
            SetStart(slot, at, true);
            return false;
        }
    }
}
