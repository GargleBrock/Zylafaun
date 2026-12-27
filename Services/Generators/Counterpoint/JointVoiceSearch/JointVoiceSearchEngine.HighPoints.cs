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
                else if (highest == height && ReachesItsHighestNote(slot, p) && LeftByALeap(slot, p, height, stop))
                    departure += HighestNoteLeftByALeapWeighs * _req.MelodicProfile!.HighestNoteLeftByLeapPrice;
            }
            return departure;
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
