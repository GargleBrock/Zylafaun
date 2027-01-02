using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C203 first amendment (2026-12-25): the voices go through the piece together, a few
    // bars at a time, and where one cannot go on they go back a bar or two.
    //
    // The outer voices are generated first, then the inner voices. Until now each voice was
    // generated for the whole piece. A place the inner voices could not get past cost one
    // planned statement of a soggetto, and then every voice was generated again from the first
    // bar and had to come through every place in one pass; so the longer the piece, the more
    // statements it lost. Now the first voice goes a few bars, the second not quite so far, the
    // inner voices behind them; then the first goes on. Where a voice finds no note at one place
    // again and again (EmptyArrivalsBeforeGoingBack), it goes back a bar, then all voices go
    // back a bar, then two, and so on, and go on from there with other choices; the music before
    // stands. Where that has been tried often at one place, in this order: a voice with nothing
    // planned there rests until its next statement, as Palestrina's do (TriesBeforeARest); the
    // nearest statement may begin at any interval from the one before it (TriesBeforeAnyInterval);
    // a statement near the place is given up (TriesAtAPlace); the voice rests for two bars; the
    // planned cadence is given up, the piece's last by its inner voices alone.
    //
    // Only where the style moves its statements (StatementsMovedToAnotherPitch).
    // ─────────────────────────────────────────────────────────────────────────
    public sealed partial class JointVoiceSearchEngine
    {
        internal static int TriesAtAPlace = 64;
        internal static int EmptyArrivalsBeforeGoingBack = 24;
        /// <summary>How often the voices may go back in one piece before a place is tried less often (24
        /// times, then 8): a count, not a clock, so that a seed gives the same piece on any machine.</summary>
        internal static int GoingsBackBeforeFewerTries = 800;
        /// <summary>After so many tries at a place a voice that sings nothing planned there rests until its
        /// next statement.</summary>
        internal static int TriesBeforeARest = 16;
        internal static int MostBarsRested = 8;
        /// <summary>After so many tries at a place the statement nearest it may begin at any interval.</summary>
        internal static int TriesBeforeAnyInterval = 8;
        internal static double NearTries = 1.5;
        /// <summary>The voices whose part in a phrase's planned cadence was given up for good.</summary>
        private readonly HashSet<(int Slot, int Phrase)> _closesGivenUp = new();

        /// <summary>Gives up the parts these voices have in the phrase's cadence. At the piece's end only the
        /// inner voices are asked. False where they were given up before.</summary>
        private bool GiveUpTheClose(int phrase, IEnumerable<int> voices)
        {
            bool any = false;
            foreach (int v in voices)
                if (_closesGivenUp.Add((v, phrase))) { _planAbandoned[v][phrase] = true; any = true; }
            return any;
        }
        /// <summary>C204 thirtieth amendment, a style's own cadence formulas only: after so many goings back
        /// near a cadence, whatever else was tried there, the other voices are released from its formula;
        /// the voices that rise and that close below keep their plan.</summary>
        internal static int TriesBeforeAFormulaIsLeft = 100;
        private readonly Dictionary<int, int> _triesAtAFormula = new();
        /// <summary>The phrase whose cadence stands within three bars after this bar, or ended with the bar
        /// before it, and the voices still held by its formula; null where there is none.</summary>
        private (int Phrase, int LastBar, List<int> Voices)? FormulaNear(int bar)
        {
            if (_req.FormulaFitting is null) return null;
            for (int g = Math.Max(0, bar - 1); g <= Math.Min(_givenCount - 1, bar + 3); g++)
            {
                if (!_givenIsPhraseLast[g]) continue;
                int phrase = _columns[_firstColumnOfGiven[g]].Phrase;
                if (phrase < 0 || phrase >= _phraseCount) continue;
                var held = Enumerable.Range(0, _req.FreeSlots.Count)
                    .Where(v => _planYielding[v][phrase] && !_planAbandoned[v][phrase] && !_closesGivenUp.Contains((v, phrase))).ToList();
                if (held.Count > 0) return (phrase, g, held);
            }
            return null;
        }
        /// <summary>Measuring switch, normally false (the tracing of the lost imitation, 2026-12-29):
        /// where the voices cannot get past a place and the stuck voice has a part in a planned cadence
        /// from one semibreve before the place to three after it, that part is given up BEFORE a
        /// statement is; not at the piece's last cadence. Per thread.</summary>
        [ThreadStatic] internal static bool ProbeClosePartBeforeAStatement;
        /// <summary>The same measuring switch for the whole planned cadence, every voice's part. Per thread.</summary>
        [ThreadStatic] internal static bool ProbeWholeCloseBeforeAStatement;

        /// <summary>The phrase in whose planned cadence the voice has a part, not yet given up, that
        /// begins from one semibreve before the place to three after it; null where there is none.</summary>
        private int? ClosePartNear(int slot, int place)
        {
            if (slot < 0 || slot >= _pinnedPitch.Length || _pinnedPitch[slot] is null) return null;
            long at = _columns[place].Start, semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            for (int u = 0; u < _columns.Length; u++)
                if (_pinnedPitch[slot][u] is not null && _columns[u].Phrase is >= 0 and int q && q < _phraseCount - 1
                    && !_planAbandoned[slot][q] && _columns[u].Start >= at - semibreve && _columns[u].Start <= at + 3 * semibreve)
                    return q;
            return null;
        }

        /// <summary>The places from which all voices once went sixteen bars back, when nothing near was
        /// left to give up.</summary>
        private readonly HashSet<int> _wentFurtherBack = new();
        private int _goingsBack;
        private int TriesNow => _goingsBack < GoingsBackBeforeFewerTries ? TriesAtAPlace
            : Math.Min(TriesAtAPlace, _goingsBack < 2 * GoingsBackBeforeFewerTries ? 24 : 8);
        /// <summary>The bars the last voices go at a time, and by how many each group of voices
        /// before them is ahead of the next.</summary>
        internal static int BarsAtATime = 8, BarsAhead = 3;

        /// <summary>The bars gone back at each try in turn, by the stuck voices alone or by all.</summary>
        private static readonly (int Bars, bool All)[] GoingBackInTurn =
            { (1, false), (1, true), (2, false), (2, true), (4, true), (3, false), (6, true), (8, true) };

        /// <summary>True while the voices are generated a few bars at a time.</summary>
        private bool _goesBack;
        /// <summary>The column the phase now running stops before, and the one it began from.</summary>
        private int _windowStop = int.MaxValue, _windowFrom;
        /// <summary>A planned note was refused too often: the phase ends there and goes back.</summary>
        private bool _stuckAtAStatement;
        /// <summary>False while a phase's end is not the piece's: its notes' reports are written at the last.</summary>
        private bool _reportAtCommit = true;

        /// <summary>Generates the groups of voices, a few bars at a time. Dead: null when every voice is
        /// finished; otherwise where the search ended.</summary>
        private (JointVoiceSearchDeadEnd? Dead, PhaseState? State) RunGroupsGoingBack(List<List<int>> groups, ref int phaseIndex)
        {
            var states = new PhaseState?[groups.Count];
            var tries = new int[_givenCount + 1];
            int end = Math.Min(_columns.Length, _stopColumn);
            _goesBack = true;
            _goingsBack = 0;
            try
            {
                for (int reach = BarsAtATime; ; reach += BarsAtATime)
                {
                    bool last = StopOf(groups.Count - 1, groups.Count, reach) >= end;
                    _reportAtCommit = last;
                    if (reach > BarsAtATime && states[0] is { } top) HandOnTheHighestNote(top, StopOf(0, groups.Count, reach - BarsAtATime));
                    foreach (var standing in states) if (standing is not null) StandNoLonger(standing);
                    for (int k = 0; k < groups.Count;)
                    {
                        _windowStop = StopOf(k, groups.Count, reach);
                        var (dead, st) = GoOnWith(phaseIndex++, groups[k], _committed.Any(c => c is not null), states[k]);
                        if (k == 0) dead = WrittenByItsPlan(ref st, dead, groups, ref phaseIndex);
                        states[k] = st;
                        if (dead is null) { k++; continue; }
                        if (dead.Cause is not (DeadEndCause.PhraseWorkBudgetExhausted or DeadEndCause.SearchSpaceExhausted or DeadEndCause.VisitCapExhausted))
                            return (dead, st);
                        if (GoBack(states, groups, k, dead, tries) is not int goOnWith)
                        {
                            for (int j = groups.Count - 1; j >= 0; j--)
                                if (states[j] is { } standing) { StandNoLonger(standing); UnwindStanding(standing); }
                            return (dead, st);
                        }
                        k = goOnWith;
                    }
                    if (last) return (null, null);
                }
            }
            finally
            {
                _goesBack = false;
                _windowStop = int.MaxValue;
                _windowFrom = 0;
                _reportAtCommit = true;
                _stuckAtAStatement = false;
            }
        }

        private int StopOf(int group, int groups, int reach)
        {
            int bar = reach + BarsAhead * (groups - 1 - group);
            return bar >= _givenCount ? _columns.Length : _firstColumnOfGiven[bar];
        }

        /// <summary>The group begins, or goes on from where its decisions stand.</summary>
        private (JointVoiceSearchDeadEnd? Dead, PhaseState State) GoOnWith(int phaseIndex, List<int> voices, bool priorComposed, PhaseState? st)
        {
            _stuckAtAStatement = false;
            _asBegun = (_jitterSalt, _movable?.Select(s => s.At).ToArray() ?? Array.Empty<int>());
            _windowFrom = st is { Trail.Count: > 0 } ? st.Frontier.Min() : 0;
            if (st is null) return RunPhase(phaseIndex, voices, priorComposed);
            FitStatementsOf(voices, st.Trail.Count > 0 ? st.HighWater + 1 : 0);
            PrepareCompletableTable(voices);
            PrepareCompleteTriadsAhead(voices);
            return RunPhaseLoop(phaseIndex, voices, priorComposed, st);
        }

        /// <summary>Takes the voices back before the place where the group <paramref name="k"/> could not go
        /// on; gives up a statement near it when it has been tried often enough. Returns the group
        /// to go on with; null where nothing is left to try.</summary>
        private int? GoBack(PhaseState?[] states, List<List<int>> groups, int k, JointVoiceSearchDeadEnd dead, int[] tries)
        {
            var stuck = states[k]!;
            _goingsBack++;
            int place = dead.OnsetIndex, most = 0, slot = dead.SlotIndex;
            for (int i = 0; i < stuck.Voices.Count; i++)
                for (int c = 0; c < _columns.Length; c++)
                    if (stuck.EmptyArrivals[i][c] > most) { most = stuck.EmptyArrivals[i][c]; place = c; slot = stuck.Voices[i]; }
            int bar = Math.Max(0, _columns[place].GivenIndex), key = bar / 3;

            int firstBar;
            bool all;
            (int Slot, int Key)? givenUp = null;
            // The tries at the places near this one count with its own: a voice that cannot pass
            // stops now at one bar, now at the next.
            int near = 0;
            for (int n = Math.Max(0, key - 2); n <= Math.Min(tries.Length - 1, key + 2); n++) near += tries[n];
            void BeginCounting() { for (int n = Math.Max(0, key - 2); n <= Math.Min(tries.Length - 1, key + 2); n++) tries[n] = 0; }
            bool Often(int allowed) => tries[key] >= allowed || near >= NearTries * allowed;
            (int From, int To)? rest = null;
            // For the test tap ProbeRelief: what was done, and the statement given up.
            string did, statement = "|", stuckName = slot >= 0 && slot < _req.FreeSlots.Count ? _req.FreeSlots[slot].Name : "";
            if (FormulaNear(bar) is { } formula
                && (_triesAtAFormula[formula.Phrase] = _triesAtAFormula.GetValueOrDefault(formula.Phrase) + 1) >= Math.Min(TriesBeforeAFormulaIsLeft, 2 * TriesNow)
                && GiveUpTheClose(formula.Phrase, formula.Voices))
            {
                BeginCounting();
                all = true;
                firstBar = Math.Min(bar, formula.LastBar) - 2;
                did = "the formula of the cadence given up";
            }
            // C203 second amendment: where the style's stuck voice does not rest early, it rests only when
            // the place has been tried as often as would have a statement given up.
            else if (Often(_req.StuckVoiceRestsEarly ? Math.Min(TriesBeforeARest, TriesNow) : TriesNow) && RestUntilTheNextStatement(slot, bar) is { } resting)
            {
                BeginCounting();
                rest = resting;
                all = false;
                firstBar = Math.Min(bar - 2, resting.From - 1);
                did = "the voice rests until its next statement";
            }
            else if (Often(Math.Min(TriesBeforeAnyInterval, TriesNow)) && NearestStatement(place, 4) is { } held && _atAnyInterval.Add((held.Slot, held.Key)))
            {
                BeginCounting();
                all = true;
                firstBar = Math.Min(bar - 2, held.Bar - 1);
                did = "the nearest statement may begin at any interval";
            }
            else if (!Often(TriesNow))
            {
                (int back, all) = GoingBackInTurn[tries[key]++ % GoingBackInTurn.Length];
                firstBar = bar - back;
                did = "the voices go back";
            }
            else if (ProbeClosePartBeforeAStatement && !ProbeWholeCloseBeforeAStatement && ClosePartNear(slot, place) is int itsClose && GiveUpTheClose(itsClose, new[] { slot }))
            {
                BeginCounting();
                all = true;
                firstBar = bar - 2;
                did = "the stuck voice's part of the planned cadence given up";
            }
            else if (ProbeWholeCloseBeforeAStatement && Enumerable.Range(0, _req.FreeSlots.Count).Select(v => ClosePartNear(v, place)).FirstOrDefault(q => q is not null) is int theClose
                && GiveUpTheClose(theClose, groups.SelectMany(g => g)))
            {
                BeginCounting();
                all = true;
                firstBar = bar - 2;
                did = "the whole planned cadence given up before a statement";
            }
            else if (GiveUpTheNearestStatement(place, dead.Cause) is { } lost)
            {
                BeginCounting();
                givenUp = (lost.Slot, lost.Key);
                all = true;
                firstBar = Math.Min(bar - 2, lost.Bar - 1);
                did = "a statement given up";
                statement = string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"{_req.FreeSlots[lost.Slot].Name}|{_columns[_firstColumnOfGiven[Math.Max(0, lost.Bar)]].Start / (Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##}");
            }
            else if (RestUntilTheNextStatement(slot, bar, orForTwoBars: true) is { } pausing)
            {
                BeginCounting();
                rest = pausing;
                all = true;
                firstBar = Math.Min(bar - 2, pausing.From - 1);
                did = "the voice rests for two bars";
            }
            else if (_columns[place].Phrase is >= 0 and int close && GiveUpTheClose(close, close < _phraseCount - 1 ? groups.SelectMany(g => g) : k > 0 ? groups[k] : new List<int>()))
            {
                BeginCounting();
                all = true;
                firstBar = bar - 2;
                did = "the planned cadence given up";
                Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"The planned cadence of phrase {close + 1} is given up: no way past bar {bar + 1}.");
            }
            else if (_wentFurtherBack.Add(key))
            {
                BeginCounting();
                all = true;
                firstBar = bar - 16;
                did = "all voices go sixteen bars back";
            }
            else
            {
                ProbeRelief?.Invoke(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"nothing left to try|{_columns[place].Start / (Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##}|{_columns[place].Phrase}|{stuckName}||"));
                return null;
            }
            ProbeRelief?.Invoke(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{did}|{_columns[place].Start / (Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##}|{_columns[place].Phrase}|{stuckName}|{statement}"));

            int first = _firstColumnOfGiven[Math.Max(0, firstBar)];
            int from = all ? 0 : k;
            // Not into the middle of a statement of the voices that go back: to its first note.
            if (_movable is not null)
                foreach (var s in _movable)
                    if (s.Cols[0] < first && s.Cols[^1] >= first && !GivenUp(s) && groups.FindIndex(g => g.Contains(s.Slot)) >= from)
                        first = Math.Min(first, s.Cols[0]);

            // The first of them goes back to there; each later one as far as the notes of those
            // before it that sound up to there, for what it sang against them was judged by how
            // they went on.
            int backTo = first;
            for (int j = groups.Count - 1; j >= from; j--) if (states[j] is { } standing) StandNoLonger(standing);
            for (int j = from; j < groups.Count; j++)
            {
                if (states[j] is not { } standing) continue;
                GoBackTo(standing, backTo, first);
                foreach (int v in groups[j])
                    if (first > 0 && SoundingStartOf(v, first - 1) is >= 0 and int begun) backTo = Math.Min(backTo, begun);
            }

            if (givenUp is var (itsSlot, itsKey)) FreeTheRhythmOf(itsSlot, itsKey);
            if (rest is var (restFrom, restTo)) Rest(slot, restFrom, restTo, bar);
            if (givenUp is not null || rest is not null)
            {
                int its = givenUp?.Slot ?? slot;
                foreach (var standing in states)
                    if (standing is not null && standing.Voices.IndexOf(its) is >= 0 and int local)
                        (standing.Frontier[local], standing.PendingFigureGiven[local]) = NextWork(its,
                            standing.Trail.FindLast(d => d.Voice == its && !d.IsFigureDecision)?.Onset ?? -1);
            }
            if (all) LayStatementsAnew(first, asPlanned: tries[key] / GoingBackInTurn.Length % 2 == 0);

            GiveTheirChanceAgain(first, groups, from);
            return from;
        }

        /// <summary>The cadences and suspensions that begin after the column have their chance again.</summary>
        private void GiveTheirChanceAgain(int first, List<List<int>> groups, int from)
        {
            long time = _columns[first].Start;
            for (int zone = 0; zone < _planAbandoned[0].Length; zone++)
            {
                bool ahead = true;
                foreach (var spans in _futureCadencePinSpans)
                    foreach (var sp in spans)
                        if (sp.Phrase == zone && sp.Start < time) { ahead = false; break; }
                if (!ahead) continue;
                for (int j = from; j < groups.Count; j++)
                    foreach (int v in groups[j]) _planAbandoned[v][zone] = false;
                foreach (var (v, given) in _closesGivenUp) if (given == zone) _planAbandoned[v][zone] = true;
            }
            int firstGiven = Math.Max(0, _columns[first].GivenIndex);
            foreach (var bySlot in _movingApproach)
                if (bySlot is not null)
                    foreach (var (given, moving) in bySlot) if (given >= firstGiven) moving.GivenUp = 0;
            for (int f = 0; f < _figures.Length; f++)
                if (_figures[f].PrepCol >= first) _figureAbandoned[f] = false;
            _figureFailures.Clear();
            _pinFailures.Clear(); _parallelOnlyWayArrivals.Clear(); _lineCloseGateFailures.Clear(); _requiredToneFailures.Clear();
            _entryPinFailures.Clear();
        }

        /// <summary>Takes back every decision from the column <paramref name="from"/> on, and every
        /// note that would sound past the column <paramref name="clearOf"/>.</summary>
        private void GoBackTo(PhaseState st, int from, int clearOf)
        {
            while (st.Trail.Count > 0 && (st.Trail[^1].Onset >= from || AnyNoteSoundsPast(st, clearOf)))
            {
                var d = st.Trail[^1];
                st.Trail.RemoveAt(st.Trail.Count - 1);
                Undo(st, d);
                ReturnDecision(d);
            }
            int first = st.Trail.Count > 0 ? Math.Min(from, st.Trail[^1].Onset + 1) : 0;
            st.HighWater = 0;
            foreach (var d in st.Trail) st.HighWater = Math.Max(st.HighWater, d.Onset);
            st.FloorBlocked = st.VisitBlocked = false;
            for (int i = 0; i < st.Voices.Count; i++)
            {
                Array.Clear(st.Visits[i], first, _columns.Length - first);
                Array.Clear(st.Exhausts[i], first, _columns.Length - first);
                Array.Clear(st.EmptyArrivals[i]);
                int given = first < _columns.Length ? Math.Max(0, _columns[first].GivenIndex) : st.FigVisits[i].Length;
                if (given < st.FigVisits[i].Length) Array.Clear(st.FigVisits[i], given, st.FigVisits[i].Length - given);
            }
            Array.Clear(st.PhrasePlacements);
            st.EnumMemo?.Clear();
            st.SonorityMemo?.Clear();
            _jitterSalt += 1009;
            Count("voices-gone-back");
        }

        private bool AnyNoteSoundsPast(PhaseState st, int col)
        {
            if (col <= 0 || col >= _columns.Length) return false;
            for (int i = 0; i < st.Voices.Count; i++)
            {
                int begun = SoundingStartOf(st.Voices[i], col - 1);
                if (begun >= 0 && st.Assignment[i][begun] is not null
                    && _columns[begun].Start + SlotLength(st.Voices[i], begun) > _columns[col].Start) return true;
            }
            return false;
        }

        /// <summary>A finished group's voices are its search's again: its decisions stand.</summary>
        private void StandNoLonger(PhaseState st)
        {
            _finishedGroups.RemoveAll(group => group.Any(st.Voices.Contains));
            foreach (int v in st.Voices)
            {
                _committed[v] = null;
                _committedViolations[v] = new List<RuleViolation>();
                _committedPhraseCosts[v] = null;
            }
        }

        /// <summary>Gives up the statement one of whose notes is nearest the place, sixteen bars from it
        /// at the most. Returns its voice, number and first bar; null where there is none.</summary>
        private (int Slot, int Key, int Bar)? GiveUpTheNearestStatement(int place, DeadEndCause cause)
        {
            if (NearestStatement(place, 16) is not { } nearest) return null;
            var (slot, key, bar) = nearest;
            _entryAbandoned[slot][key] = true;
            _entryAbandonWhy[slot][key] = $"relief[{cause}, own]";
            Count("imitation-entry-abandoned");
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Imitation relief: gave up {_req.FreeSlots[slot].Name}'s entry at bar {bar + 1}: no way past bar {_columns[place].GivenIndex + 1} after {TriesNow} tries ({cause}).");
            return nearest;
        }

        /// <summary>The statement one of whose notes is nearest the place, so many bars from it at the most.</summary>
        private (int Slot, int Key, int Bar)? NearestStatement(int place, int bars)
        {
            int slot = -1, key = -1;
            long best = bars * (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1, at = _columns[place].Start;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                for (int u = 0; u < _columns.Length; u++)
                    if (_imitationPinnedPitch[v][u] is not null && Math.Abs(_columns[u].Start - at) < best
                        && EntryKeyAt(v, u) is int its && !_entryAbandoned[v][its])
                    { best = Math.Abs(_columns[u].Start - at); slot = v; key = its; }
            if (slot < 0) return null;
            int firstBar = int.MaxValue;
            for (int u = 0; u < _columns.Length; u++)
                if (_imitationPinnedPitch[slot][u] is not null && EntryKeyAt(slot, u) == key) firstBar = Math.Min(firstBar, _columns[u].GivenIndex);
            return (slot, key, firstBar);
        }

        /// <summary>The statements that may begin at any interval from the one before, since no way on
        /// was found with a fourth, a fifth or an octave.</summary>
        private readonly HashSet<(int Slot, int Key)> _atAnyInterval = new();

        private readonly List<(int Slot, int Given, GivenNoteRhythm Shape, (int Col, int Pitch)[] Pins)> _rhythmsFreed = new();

        /// <summary>A statement given up: the bars whose rhythm it prescribed are the voice's own again. A
        /// bar in which a cadence or a suspension fixes a note, or the voice rests, stays as planned.</summary>
        private void FreeTheRhythmOf(int slot, int key)
        {
            for (int g = 0; g < _givenCount; g++)
            {
                if (_entryKeyOfGiven[slot][g] != key || !_figureForced[slot][g] || _figureOf[slot][g] is not GivenNoteRhythm shape) continue;
                // C205: its first note, after a minim of rest, is no longer held over the bar line.
                if (shape == GivenNoteRhythm.SuspensionAttack && TieHolderInto(slot, g) < 0)
                {
                    _figureOf[slot][g] = shape = GivenNoteRhythm.RestThenNote;
                    _slotRunsPast[slot][_figureTable[g][(int)shape]![0].Col] = false;
                    _tiesCut.Add((slot, g));
                }
                if (shape == GivenNoteRhythm.RestThenNote || _keptFigureForced?[slot]?[g] == true
                    || (_voiceGivenEnd?[slot] is { } ends && ends[g] != long.MaxValue)
                    || _strikeAtGiven.ContainsKey((slot, g)) || _figurePreferred.ContainsKey((slot, g))
                    || _figureTable[g].Any(attacks => attacks is null)) continue;
                int from = _firstColumnOfGiven[g], to = g + 1 < _givenCount ? _firstColumnOfGiven[g + 1] : _columns.Length;
                bool planned = false, its = false;
                for (int c = from; c < to; c++)
                {
                    planned |= _pinnedPitch[slot][c] is not null;
                    its |= _imitationPinnedPitch[slot][c] is not null;
                }
                if (!planned && its) FreeTheRhythm(slot, g);
            }
        }

        private readonly List<(int Slot, int Given)> _tiesCut = new();

        private void FreeTheRhythm(int slot, int g)
        {
            var shape = _figureOf[slot][g]!.Value;
            var pins = new List<(int, int)>();
            for (int c = _firstColumnOfGiven[g]; c < _columns.Length && _columns[c].GivenIndex == g; c++)
                if (_imitationPinnedPitch[slot][c] is int pitch) { pins.Add((c, pitch)); _imitationPinnedPitch[slot][c] = null; }
            UnwriteFigure(slot, g, _figureTable[g][(int)shape]!.Select(a => a.Col).ToArray());
            _figureForced[slot][g] = false;
            _rhythmsFreed.Add((slot, g, shape, pins.ToArray()));
        }

        private readonly List<(int Slot, int Given)> _barsRested = new();

        /// <summary>A voice that finds no way on, where nothing is planned for it, rests from that bar until
        /// its next statement, as Palestrina's voices do. False where it has something else to
        /// sing first, has sung less than three bars since its last rest, or would leave fewer than
        /// two others singing. With <paramref name="orForTwoBars"/> it may also rest two bars and
        /// begin again freely.</summary>
        private (int From, int To)? RestUntilTheNextStatement(int slot, int bar, bool orForTwoBars = false)
        {
            if (!_dyn[slot] || bar < 1) return null;
            bool Keeps(int g)   // something the voice is to sing there, or fewer than two others sing
            {
                if (_blockGiven[g] || _pinsByGiven[slot][g] is { Count: > 0 } || _imitPinsByGiven[slot][g] is { Count: > 0 }
                    || _strikeAtGiven.ContainsKey((slot, g)) || _figurePreferred.ContainsKey((slot, g))) return true;
                int end = g + 1 < _givenCount ? _firstColumnOfGiven[g + 1] : _columns.Length;
                for (int c = _firstColumnOfGiven[g]; c < end; c++)
                    if (_pinnedPitch[slot][c] is not null || _keptFixedCol?[slot]?[c] == true
                        || (_imitationPinnedPitch[slot][c] is not null && !EntryGivenUp(slot, EntryKeyAt(slot, c)))) return true;
                int others = 0;
                for (int v = 0; v < _req.FreeSlots.Count; v++) if (v != slot && !(_givenRemoved[v] is { } gone && gone[g])) others++;
                return others < 2;
            }
            int from = bar, to = bar;
            while (to < _givenCount && to - bar < MostBarsRested && !_givenRemoved[slot][to] && !Keeps(to)) to++;
            if (to == bar || to >= _givenCount) return null;
            // Its last rest is less than three bars back: the two are one, where it was to sing nothing planned between them.
            int sungFrom = bar;
            while (sungFrom > 0 && !_givenRemoved[slot][sungFrom - 1]) sungFrom--;
            if (bar - sungFrom < 3)
            {
                for (int g = sungFrom; g < bar; g++) if (Keeps(g)) return null;
                from = sungFrom;
            }
            if (from == 0) return null;
            bool itsStatementFollows = _givenRemoved[slot][to];
            for (int c = _firstColumnOfGiven[to]; !itsStatementFollows && c < _columns.Length && _columns[c].GivenIndex == to; c++)
                itsStatementFollows = _imitationPinnedPitch[slot][c] is not null && !EntryGivenUp(slot, EntryKeyAt(slot, c));
            if (itsStatementFollows) return (from, to);
            return orForTwoBars ? (from, Math.Min(to, bar + 2)) : null;
        }

        private void Rest(int slot, int from, int to, int bar)
        {
            for (int g = from; g < to; g++)
            {
                if (_figureForced[slot][g]) FreeTheRhythm(slot, g);
                _givenRemoved[slot][g] = true;
                _barsRested.Add((slot, g));
            }
            if (_lastBarBeforeRest?[slot] is { } last) last[from - 1] = true;
            Count("voice-rests-until-its-statement");
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"{_req.FreeSlots[slot].Name} rests from bar {from + 1} to bar {to}: no way past bar {bar + 1}.");
        }

        /// <summary>A fresh attempt, with every statement planned again: its rhythm too.</summary>
        private void RhythmsAsPlanned()
        {
            foreach (var (slot, g) in _barsRested) _givenRemoved[slot][g] = false;
            _barsRested.Clear();
            _closesGivenUp.Clear();
            _wentFurtherBack.Clear();
            _atAnyInterval.Clear();
            foreach (var (slot, g) in _tiesCut)
            {
                _figureOf[slot][g] = GivenNoteRhythm.SuspensionAttack;
                _slotRunsPast[slot][_figureTable[g][(int)GivenNoteRhythm.SuspensionAttack]![0].Col] = true;
            }
            _tiesCut.Clear();
            foreach (var (slot, g, shape, pins) in _rhythmsFreed)
            {
                _figureOf[slot][g] = shape;
                _figureForced[slot][g] = true;
                var attacks = _figureTable[g][(int)shape]!;
                for (int a = 0; a < attacks.Length; a++)
                {
                    SetStart(slot, attacks[a].Col, true);
                    _slotIsStrong[slot][attacks[a].Col] = attacks[a].IsStrong;
                    _slotRunsPast[slot][attacks[a].Col] = attacks[a].RunsPast;
                    _slotSubdivIndex[slot][attacks[a].Col] = a;
                    _slotSubdivCount[slot][attacks[a].Col] = attacks.Length;
                }
                foreach (var (col, pitch) in pins) _imitationPinnedPitch[slot][col] = pitch;
            }
            _rhythmsFreed.Clear();
        }
    }
}
