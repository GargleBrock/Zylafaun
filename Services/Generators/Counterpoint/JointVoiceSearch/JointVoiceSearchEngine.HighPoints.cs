using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Designs;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C207 (2026-12-26): the top voice is written to the high points planned for it.
    //
    // The planned heights are goals of the search (GoalsOfTheHighPoints), and a goal is a price:
    // it can only choose among the notes that may stand at a place. A phrase has some seven notes
    // of the top voice, the statements and cadences planned for the other voices refuse most
    // pitches beside each, and the highest note is often too far to leap to; so the price alone
    // brought the highest note into two of five phrases planned to reach it. The top voice goes
    // first, some bars ahead of the others. Now, when it has gone a stretch, that stretch is read
    // against its plan; where a phrase stops short of the highest note, or goes above its height,
    // the stretch is written again with other choices, and the best of the writings stands. The
    // statements of the soggetto keep their pitches meanwhile: laid on others at each writing,
    // fewer of them could be sung (61.9 against 63.6% of phrases in imitation, 96 pieces).
    // A phrase that ends without the highest note it was to reach hands it on to the next.
    // ─────────────────────────────────────────────────────────────────────────
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>How often a stretch of the top voice is written at the most, for its high points.</summary>
        internal static int WritingsForTheHighPoints = 14;

        /// <summary>A phrase the stretch ends in is read once so much of it has been written.</summary>
        private const double PhraseWrittenEnough = 0.6;

        /// <summary>The top voice has gone a stretch: written again while it departs from its planned
        /// heights, the best of the writings kept. Returns how the search ended.</summary>
        private JointVoiceSearchDeadEnd? WrittenByItsPlan(ref PhaseState st, JointVoiceSearchDeadEnd? dead, List<List<int>> groups, ref int phaseIndex)
        {
            int slot = st.Voices[0], first = _windowFrom;
            if (dead is not null || st.Voices.Count != 1 || _req.FreeSlots[slot].HighestByPhrase is null
                || !((_req.MelodicProfile?.TopVoiceCeilingStrength ?? 0.0) > 0)) return dead;
            double best = DepartureFromThePlan(slot, first);
            if (best <= 0) return null;
            var (bestSalt, bestPitches) = _asBegun;
            bool bestStands = true;
            for (int writing = 1; writing < WritingsForTheHighPoints && best > 0; writing++)
            {
                TakeBack(st, first, groups);
                PutStatementsOn(bestPitches);
                var (again, state) = GoOnWith(phaseIndex++, groups[0], priorComposed: _committed.Any(c => c is not null), st);
                st = state;
                double departure = again is null ? DepartureFromThePlan(slot, first) : double.MaxValue;
                bestStands = departure < best;
                if (bestStands) (best, bestSalt, bestPitches) = (departure, _asBegun.Salt, _asBegun.Pitches);
            }
            Count(best <= 0 ? "high-points-as-planned" : "high-points-not-all-as-planned");
            if (!bestStands)
            {
                // The best of them once more, from the same beginning.
                TakeBack(st, first, groups);
                _jitterSalt = bestSalt;
                PutStatementsOn(bestPitches);
                var (deadAtLast, last) = GoOnWith(phaseIndex++, groups[0], priorComposed: _committed.Any(c => c is not null), st);
                st = last;
                if (deadAtLast is not null) return deadAtLast;
            }
            return null;
        }

        /// <summary>What a writing of a stretch began from: the search's choices among near equals, and
        /// the pitch each statement stood on.</summary>
        private (int Salt, int[] Pitches) _asBegun = (0, Array.Empty<int>());

        private void PutStatementsOn(int[] pitches)
        {
            for (int m = 0; _movable is not null && m < _movable.Count; m++) PutOn(_movable[m], pitches[m]);
        }

        private void TakeBack(PhaseState st, int first, List<List<int>> groups)
        {
            StandNoLonger(st);
            GoBackTo(st, first, clearOf: 0);
            GiveTheirChanceAgain(first, groups, 0);
        }

        /// <summary>The heights the search works to, voice by voice: the planned ones, but where a
        /// phrase could not reach the highest note a later phrase is to reach it.</summary>
        private int[]?[]? _heights;

        /// <summary>A fresh attempt: the heights as planned.</summary>
        private void HeightsAsPlanned()
        {
            _heights = _req.FreeSlots.Any(v => v.HighestByPhrase is not null)
                ? _req.FreeSlots.Select(v => v.HighestByPhrase is null ? null : Enumerable.Range(0, _phraseCount).Select(v.HighestIn).ToArray()).ToArray() : null;
            if (_heights is null) return;
            for (int s = 0; s < _heights.Length; s++)
                for (int p = 0; _heights[s] is { } heights && p < heights.Length; p++) SetHeight(s, p, heights[p]);
        }

        /// <summary>How high the voice is to go in the phrase; its range's highest note without a plan.</summary>
        private int HeightOf(int slot, int phrase)
            => _heights?[slot] is { } heights && phrase >= 0 && phrase < heights.Length ? heights[phrase] : _req.FreeSlots[slot].Window.Highest;

        /// <summary>Whether the voice is to reach the highest note of its range in the phrase.</summary>
        private bool ReachesItsHighestNote(int slot, int phrase)
            => _heights?[slot] is not null && HeightOf(slot, phrase) == _req.FreeSlots[slot].Window.Highest;

        /// <summary>All voices have come through a stretch, and the top voice goes on from the column: a phrase
        /// that ended before it without the highest note it was to reach hands it on to the next
        /// phrase that is for the greater part still to be written, of the same half of the piece where the
        /// style has the note early and late.</summary>
        private void HandOnTheHighestNote(PhaseState top, int column)
        {
            int slot = top.Voices[0];
            if (top.Voices.Count != 1 || _heights?[slot] is null || column >= _columns.Length) return;
            for (int p = 0; p < _phraseCount && _phraseLastCol[p] < column; p++)
            {
                if (!ReachesItsHighestNote(slot, p)) continue;
                int highest = HighestSung(slot, p, column);
                if (highest == _req.FreeSlots[slot].Window.Highest) continue;
                // Where the style has no early and late phrase, the next that is not to reach it yet.
                bool byHalves = _req.MelodicProfile?.HighestNoteEarlyAndLate ?? true;
                int halfEnds = byHalves && p < _phraseCount / 2 ? _phraseCount / 2 : _phraseCount, next = p + 1;
                while (next < halfEnds && (2 * _columns[column].Start > _columns[_phraseFirstCol[next]].Start + _columns[_phraseLastCol[next]].Start
                    || (!byHalves && ReachesItsHighestNote(slot, next)))) next++;
                if (next == halfEnds) continue;
                // A phrase the voice was silent in hands it on once, no more.
                SetHeight(slot, p, highest > int.MinValue ? highest : _req.FreeSlots[slot].Window.Highest - 1);
                SetHeight(slot, next, _req.FreeSlots[slot].Window.Highest);
                top.EnumMemo?.Clear();
                Count("high-point-handed-on");
                Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"{_req.FreeSlots[slot].Name}: phrase {p + 1} did not reach its highest note; phrase {next + 1} is to reach it.");
            }
        }

        private void SetHeight(int slot, int phrase, int height)
        {
            _heights![slot]![phrase] = height;
            if (_designBySlot?[slot] is not { } goals) return;
            for (int g = 0; g < goals.Count; g++)
                if (goals[g].Phrase == phrase && goals[g].Kind == DesignGoalKind.OwnContour)
                    goals[g] = goals[g] with { PeakPitch = height, PeakTol = ReachesItsHighestNote(slot, phrase) ? 0 : VoiceDesignPlanner.PeakTolerance };
        }

        private int HighestSung(int slot, int phrase, int stop)
        {
            int highest = int.MinValue;
            for (int c = _phraseFirstCol[phrase]; c <= _phraseLastCol[phrase] && c < stop; c++)
                if (_committed[slot]?[c] is int sung) highest = Math.Max(highest, sung);
            return highest;
        }

        /// <summary>How far the top voice, from the column on, departs from its planned heights: the
        /// semitones a phrase stops short of the highest note, where it is to reach it, and those it
        /// goes above its height.</summary>
        private double DepartureFromThePlan(int slot, int first)
        {
            double departure = 0;
            int stop = Math.Min(_windowStop, _columns.Length);
            for (int p = 0; p < _phraseCount; p++)
            {
                int from = _phraseFirstCol[p], to = _phraseLastCol[p];
                if (to < first || from >= stop) continue;
                int highest = HighestSung(slot, p, stop);
                if (highest == int.MinValue) continue;
                int height = HeightOf(slot, p);
                if (highest > height) departure += highest - height;
                else if (highest < height && ReachesItsHighestNote(slot, p) && (to < stop
                    || _columns[stop - 1].Start - _columns[from].Start >= PhraseWrittenEnough * (_columns[to].Start - _columns[from].Start)))
                    departure += ShortOfTheHighestNoteWeighs * (height - highest);
                else if (highest == height && ReachesItsHighestNote(slot, p) && LeapFromTheHighestNoteIsPriced(p) && LeftByALeap(slot, p, height, stop))
                    departure += HighestNoteLeftByALeapWeighs * _req.MelodicProfile!.HighestNoteLeftByLeapPrice;
                // C207 third amendment: a style that looks ahead from the highest note counts such a
                // leap in every phrase.
                else if (LooksAheadFromTheHighestNote && highest == _req.FreeSlots[slot].Window.Highest && LeapFromTheHighestNoteIsPriced(p) && LeftByALeap(slot, p, highest, stop))
                    departure += HighestNoteLeftByALeapWeighs * _req.MelodicProfile!.HighestNoteLeftByLeapPrice;
            }
            return departure;
        }

        // ── C207 third amendment (2026-12-31, his order for Lassus's style: "fix the problem with the leaps") ──
        // The top voice left its highest note by a leap at 19% of its strikes, Lassus at 12. In two
        // thirds of the leaps no step down could be sung: each clashed with a note already planned
        // for another voice, or with one standing. The price on the leap comes when the highest note
        // stands already; so the way down is looked for before the note is taken.

        /// <summary>C203 second amendment: whether the price on a leap from the highest note is in force in
        /// the phrase: in the style's share of the phrases (HighestNoteLeftByLeapPricedShare), drawn from the
        /// seed and the phrase alone.</summary>
        private bool LeapFromTheHighestNoteIsPriced(int phrase)
            => _req.MelodicProfile is not { HighestNoteLeftByLeapPricedShare: < 1 } style
                || (phrase >= 0 && TopVoiceHighPoints.Roll(_req.Seed, phrase, 9) < style.HighestNoteLeftByLeapPricedShare);

        /// <summary>Whether the style looks for a step down before the top voice takes its highest note.</summary>
        private bool LooksAheadFromTheHighestNote => _highestNoteWithoutAStepDownPrice > 0;

        /// <summary>The style's price, under the technique By length pitch together; read once a search.</summary>
        private double _highestNoteWithoutAStepDownPrice;

        /// <summary>The highest note of a voice's range, as the plan of its high points reads it.</summary>
        private int HighestNoteOf(int slot) => TopVoiceHighPoints.HighestNote(_req.FreeSlots[slot].Window, _req.Mode);

        /// <summary>What the way down from the top voice's highest note adds to a note's price: the
        /// highest note itself where no step down could follow it; a leap down from it (in a phrase
        /// planned to reach it <see cref="DesignPrice"/> has that); and a note of a voice written
        /// together with the top voice that leaves it no step down.</summary>
        private double WayDownPrice(PhaseState st, int slot, int col, int pitch, int? ownPrev)
        {
            if (_registerRank[slot] != 0) return LeavesTheTopVoiceNoStepDown(st, slot, col, pitch, ownPrev) ? _highestNoteWithoutAStepDownPrice : 0;
            int highest = HighestNoteOf(slot);
            if (pitch == highest) return AStepDownCanFollow(st, slot, col, highest) ? 0 : _highestNoteWithoutAStepDownPrice;
            return ownPrev == highest && highest - pitch > 2 && ContiguousWithPrev(slot, col)
                && LeapFromTheHighestNoteIsPriced(_columns[col].Phrase)
                && !(_designBySlot is not null && ReachesItsHighestNote(slot, _columns[col].Phrase))
                ? _req.MelodicProfile!.HighestNoteLeftByLeapPrice * (highest - pitch - 2) : 0;
        }

        /// <summary>Whether the voice can go on by step from the note down, by what is known of the
        /// other voices at the moment the note ends: their notes written, given and planned. Where
        /// a rest follows it there is nothing to leave by leap.</summary>
        private bool AStepDownCanFollow(PhaseState st, int slot, int col, int highest)
        {
            long moment = _columns[col].Start + SlotLength(slot, col);
            int next = ColumnAt(moment);
            if (next < 0 || _givenRemoved[slot][_columns[next].GivenIndex]) return true;
            if (PinActive(slot, next, out int planned) || ImitationPinActive(slot, next, out planned)) return highest - planned <= 4;
            return AStepDownFits(KnownBeside(st, slot, next, moment), highest, moment);
        }

        private bool AStepDownFits(List<KnownNote> beside, int highest, long moment)
        {
            for (int step = 1; step <= 2; step++)
                if (_req.Mode.IsInMode(highest - step) && StepCanBeSung(beside, highest, highest - step, moment)) return true;
            return false;
        }

        /// <summary>The top voice, written together with this one, stands on its highest note, and
        /// this voice's note sounds when that note ends, the note after it not chosen yet: the top
        /// voice, the column and the moment. Null otherwise.</summary>
        private (int Top, int Column, long Moment)? TopNoteToGoOnFrom(PhaseState st, int slot, int col)
        {
            if (!LooksAheadFromTheHighestNote || st.Voices.Count < 2 || _registerRank[slot] == 0) return null;
            int local = st.Voices.FindIndex(v => _registerRank[v] == 0);
            if (local < 0 || st.Frontier[local] is not (> 0 and int undecided)) return null;
            int top = st.Voices[local], last = SoundingStartOf(top, Math.Min(undecided, _columns.Length) - 1);
            if (last < 0 || st.Assignment[local][last] != HighestNoteOf(top)) return null;
            long moment = _columns[last].Start + SlotLength(top, last);
            if (moment < _columns[col].Start || moment >= _columns[col].Start + SlotLength(slot, col)) return null;
            int next = ColumnAt(moment);
            if (next < undecided || _givenRemoved[top][_columns[next].GivenIndex] || PinActive(top, next, out _) || ImitationPinActive(top, next, out _)) return null;
            return (top, next, moment);
        }

        /// <summary>Whether the note leaves the top voice, on its highest note, no step down, where it
        /// had one without it.</summary>
        private bool LeavesTheTopVoiceNoStepDown(PhaseState st, int slot, int col, int pitch, int? ownPrev)
        {
            if (TopNoteToGoOnFrom(st, slot, col) is not var (top, next, moment)) return false;
            var beside = KnownBeside(st, top, next, moment, but: slot);
            int highest = HighestNoteOf(top);
            if (!AStepDownFits(beside, highest, moment)) return false;
            long start = _columns[col].Start;
            beside.Add(new KnownNote(start < moment ? pitch : ContiguousWithPrev(slot, col) ? ownPrev : null, pitch, start, start + SlotLength(slot, col),
                OfThePlan: false, LowestVoice: _registerRank[slot] == MaxRegisterRank()));
            return !AStepDownFits(beside, highest, moment);
        }

        /// <summary>One other voice at a moment: the pitch it leaves there, the one it sounds from there
        /// on, with its beginning and end.</summary>
        internal readonly record struct KnownNote(int? Before, int? Now, long Start, long End, bool OfThePlan, bool LowestVoice);

        private List<KnownNote> KnownBeside(PhaseState st, int slot, int column, long moment, int but = -1)
        {
            var known = new List<KnownNote>();
            int lowest = MaxRegisterRank();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot || v == but) continue;
                int? before = null, now = null;
                long start = 0, end = 0;
                bool ofThePlan = false;
                void Read(long from, long to, int pitch, bool planned)
                {
                    if (to == moment) before ??= pitch;
                    else if (from < moment && to > moment) (before, now, start, end, ofThePlan) = (pitch, pitch, from, to, planned);
                    else if (from == moment) (now, start, end, ofThePlan) = (pitch, from, to, planned);
                }
                foreach (int at in new[] { column > 0 ? SoundingStartOf(v, column - 1) : -1, SoundingStartOf(v, column) })
                    if (at >= 0 && StandingPitch(st, v, at) is int sung) Read(_columns[at].Start, _columns[at].Start + SlotLength(v, at), sung, planned: false);
                if (_committed[v] is null && now is null)
                {
                    foreach (var sp in _futurePinSpans[v])
                    {
                        if (sp.Start > moment) break;
                        if (sp.End >= moment && !EntryGivenUp(v, sp.Phrase)) Read(sp.Start, sp.End, sp.Pitch, planned: true);
                    }
                    foreach (var sp in _futureCadencePinSpans[v])
                    {
                        if (sp.Start > moment) break;
                        if (sp.End >= moment && !(sp.Phrase >= 0 && sp.Phrase < _planAbandoned[v].Length && _planAbandoned[v][sp.Phrase]))
                            Read(sp.Start, sp.End, sp.Pitch, planned: true);
                    }
                }
                if (before is not null || now is not null) known.Add(new KnownNote(before, now, start, end, ofThePlan, _registerRank[v] == lowest));
            }
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f] is { Sounding: true, JudgePairwise: true })
                    known.Add(new KnownNote(column > 0 ? _fixedPitch[f][column - 1] : null, _fixedPitch[f][column], moment, moment, false, true));
            return known;
        }

        /// <summary>Whether the step from the highest note is consonant with every note known beside it,
        /// or a passing crotchet inside one, and moves in fifths, octaves or unisons with none.</summary>
        internal static bool StepCanBeSung(List<KnownNote> beside, int highest, int pitch, long moment)
        {
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            foreach (var other in beside)
            {
                if (other.Now is not int now) continue;
                int apart = Math.Abs(pitch - now) % 12;
                bool passes = moment % (2 * crotchet) != 0 && other.Start < moment && other.End > moment + crotchet;
                if ((apart is 1 or 2 or 6 or 10 or 11 || (apart == 5 && (other.OfThePlan || other.LowestVoice))) && !passes) return false;
                if (apart is 0 or 7 && other.Before is int before && before > now && Math.Abs(highest - before) % 12 == apart) return false;
            }
            return true;
        }

        /// <summary>Whether the phrase is to begin on its high point, at the style's share of the phrases.</summary>
        private bool BeginsOnItsHighPoint(int phrase)
            => _heights is not null && _req.MelodicProfile is { PhraseBeginsOnItsHighPointShare: > 0 } style
                && TopVoiceHighPoints.Roll(_req.Seed, phrase, 8) < style.PhraseBeginsOnItsHighPointShare;

        /// <summary>Whether the voice falls a fourth or more from the note of that height in the phrase.</summary>
        private bool LeftByALeap(int slot, int phrase, int height, int stop)
        {
            int? before = null;
            for (int c = _phraseFirstCol[phrase]; c < stop && c < _columns.Length && c <= _phraseLastCol[phrase] + 1; c++)
            {
                if (_committed[slot]?[c] is not int sung) continue;
                if (before == height && height - sung > 4 && ContiguousWithPrev(slot, c)) return true;
                before = sung;
            }
            return false;
        }

        /// <summary>The highest note left by a leap weighs so much for each point of the style's price
        /// (HighestNoteLeftByLeapPrice), against a semitone above a planned height.</summary>
        internal static double HighestNoteLeftByALeapWeighs = 0.08;

        /// <summary>A semitone short of the highest note weighs so many above a planned height.</summary>
        internal static double ShortOfTheHighestNoteWeighs = 3;
    }
}
