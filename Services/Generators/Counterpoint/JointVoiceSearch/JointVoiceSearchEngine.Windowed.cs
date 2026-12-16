using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // The windowed leader/follower negotiation — the user's own design, ruling
    // C10-3, with C10-4/6/7 fixing its three quantities and C10-8 leaving two
    // policies to be settled by measurement rather than by ruling.
    //
    // His words for the shape (C10-3): "one voice solves a few notes, and the
    // other one tries to do a few notes ... the first voice generate 3 notes and
    // the second tries to fit it."
    //
    //   C10-4  the SOPRANO leads; its constraints outrank the follower's.
    //   C10-6  the window is a stretch of TIME equal to three GIVEN notes — not
    //          three of the leader's own notes. Both voices write whatever fills
    //          it, so the unit of negotiation is the same for every species.
    //   C10-7  when the follower solves fewer than all three, the leader backs
    //          up by the number of UNSOLVED given-note positions, and the window
    //          restarts from where the follower got to.
    //   C10-8  what the leader varies when it re-proposes, and what happens when
    //          a window runs out of proposals, are OPTIONS here (WindowReproposal
    //          and WindowExhaustion) — the sweep decides them, and a policy that
    //          loses solutions must be reported as such, not merely ranked.
    //
    // Everything below reuses the search machinery of the main engine file:
    // Enumerate ranks and gates the candidates, TryPlace runs the whole-sonority
    // test and pushes the decision, Undo retracts it. What is new is only the
    // ORDER in which the two outer voices are asked to write.
    // ─────────────────────────────────────────────────────────────────────────

    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>Ruling C10-6: the window is three given notes long.</summary>
        private const int GivenNotesPerWindow = 3;

        /// <summary>Constructs the two outer voices by the C10-3 negotiation
        /// instead of writing the soprano to the end and then the bass.</summary>
        private (JointVoiceSearchDeadEnd? Dead, PhaseState State) RunWindowedOuterPhase(
            int phaseIndex, IReadOnlyList<int> outerSlots, bool priorComposed)
        {
            int n = _columns.Length;
            int givenCount = _firstColumnOfGiven.Length - 1;
            // C10-4: outerSlots is already (soprano, bass) in creation order, so
            // the leader is the first — the highest composed voice.
            int leaderSlot = outerSlots[0], followerSlot = outerSlots[1];
            var voices = new List<int> { leaderSlot, followerSlot };

            // Reached only for STATIC outer voices (Solve's canNegotiate guard
            // falls back to Linear when an outer voice carries free figure
            // decisions, C27 2a), so the precomputed arrays are all present.
            var st = new PhaseState
            {
                Voices = voices,
                Assignment = voices.Select(_ => new int?[n]).ToArray(),
                Frontier = voices.Select(v => _firstStart[v]).ToArray(),
                PendingFigureGiven = voices.Select(_ => -1).ToArray(),
                FigVisits = voices.Select(_ => new int[Math.Max(1, _givenCount)]).ToArray(),
                Visits = voices.Select(_ => new int[n]).ToArray(),
                Exhausts = voices.Select(_ => new int[n]).ToArray(),
            };
            const int Leader = 0, Follower = 1;

            _recorder?.Record(new PhaseStartedTraceEvent(
                phaseIndex, voices.Select(v => _req.FreeSlots[v].Name).ToList()));

            // Pitches already proposed at a window's FIRST given note and found
            // not to work, per window start. Only VaryTheFirstNote reads it.
            var triedAtWindowStart = new Dictionary<int, HashSet<int>>();
            // Leader proposals already made for a window start, so
            // VaryTheLastNoteFirst never re-offers one it has already offered.
            var proposedSequences = new Dictionary<int, HashSet<string>>();

            int windowStart = 0;
            int proposals = 0;

            while (windowStart < givenCount)
            {
                if (_steps > _limits.MaxSteps)
                    return (BuildDeadEnd(st, leaderSlot, _firstColumnOfGiven[windowStart],
                        DeadEndCause.StepBudgetExhausted, priorComposed), st);

                int windowLength = Math.Min(GivenNotesPerWindow, givenCount - windowStart);
                int from = _firstColumnOfGiven[windowStart];
                int to = _firstColumnOfGiven[windowStart + windowLength];

                // ── The leader writes the window ──
                var excluded = _req.Reproposal == WindowReproposal.VaryTheFirstNote
                    && triedAtWindowStart.TryGetValue(windowStart, out var used) ? used : null;
                int leaderDepth = st.Trail.Count;
                bool leaderWrote = WriteRange(st, Leader, from, to, excluded);

                if (leaderWrote && _req.Reproposal == WindowReproposal.VaryTheLastNoteFirst)
                {
                    // Refuse a repeat of a proposal already made for this window
                    // start; resume the leader's own search until a fresh one
                    // appears. This is what distinguishes the two policies: here
                    // the LAST note moves first and the earlier notes are kept.
                    var seen = proposedSequences.TryGetValue(windowStart, out var s)
                        ? s : proposedSequences[windowStart] = new HashSet<string>(StringComparer.Ordinal);
                    while (leaderWrote && !seen.Add(ProposalKey(st, Leader, from, to)))
                    {
                        Count("window-reproposal");
                        leaderWrote = ResumeRange(st, Leader, from, to, leaderDepth);
                    }
                }

                if (!leaderWrote)
                {
                    UnwindTo(st, leaderDepth);
                    var exhausted = HandleWindowExhaustion(
                        st, Leader, Follower, ref windowStart, ref proposals,
                        triedAtWindowStart, proposedSequences, leaderSlot, priorComposed);
                    if (exhausted is not null) return (exhausted, st);
                    continue;
                }

                // ── The follower fits as much of the window as it can ──
                int solved = FollowerFit(st, Follower, windowStart, windowLength);

                if (solved >= windowLength)
                {
                    // Full success: the window stands and the leader moves on.
                    windowStart += windowLength;
                    proposals = 0;
                    continue;
                }

                // ── Partial success (C10-7) ──
                // The leader retracts its writing over the UNSOLVED given-note
                // positions — everything from windowStart + solved on — and the
                // window restarts from where the follower got to. Whatever both
                // voices wrote over the solved positions stays standing.
                Count("window-partial");
                // Read the leader's opening note BEFORE retracting it: with
                // nothing solved the same window start is attempted again, and
                // VaryTheFirstNote must know what was already offered there.
                int? leaderOpening = null;
                if (solved == 0 && _req.Reproposal == WindowReproposal.VaryTheFirstNote)
                {
                    int firstColumn = FirstStartAtOrAfter(leaderSlot, from);
                    if (firstColumn < to) leaderOpening = st.Assignment[Leader][firstColumn];
                }

                int keepTo = _firstColumnOfGiven[windowStart + solved];
                RetractFrom(st, Leader, keepTo);
                RetractFrom(st, Follower, keepTo);

                if (solved > 0)
                {
                    windowStart += solved;
                    proposals = 0;
                    continue;
                }

                if (leaderOpening is int offered)
                    (triedAtWindowStart.TryGetValue(windowStart, out var set)
                        ? set : triedAtWindowStart[windowStart] = new HashSet<int>()).Add(offered);
                UnwindTo(st, leaderDepth);

                if (++proposals <= _limits.MaxWindowProposals) continue;

                var dead = HandleWindowExhaustion(
                    st, Leader, Follower, ref windowStart, ref proposals,
                    triedAtWindowStart, proposedSequences, leaderSlot, priorComposed);
                if (dead is not null) return (dead, st);
            }

            CommitPhase(st, phaseIndex);
            return (null, st);
        }

        /// <summary>Ruling C10-8's exhaustion option. Returns a dead end when the
        /// run must stop, or null when the window backed up and the caller
        /// should carry on.</summary>
        private JointVoiceSearchDeadEnd? HandleWindowExhaustion(
            PhaseState st, int leader, int follower, ref int windowStart, ref int proposals,
            Dictionary<int, HashSet<int>> triedAtWindowStart,
            Dictionary<int, HashSet<string>> proposedSequences,
            int leaderSlot, bool priorComposed)
        {
            if (_req.Exhaustion == WindowExhaustion.FailThePhrase)
            {
                Count("window-exhausted");
                return BuildDeadEnd(st, leaderSlot, _firstColumnOfGiven[windowStart],
                    DeadEndCause.SearchSpaceExhausted, priorComposed);
            }

            // BackUpPastTheWindow: give up one given note of accepted material
            // and try again from there. The seam floor of C9-10 still binds —
            // this option widens the search, it does not escape the ruling.
            if (windowStart == 0)
            {
                Count("window-exhausted");
                return BuildDeadEnd(st, leaderSlot, 0,
                    DeadEndCause.SearchSpaceExhausted, priorComposed);
            }

            int backedUp = windowStart - 1;
            int floor = FloorOnset(st);
            if (_firstColumnOfGiven[backedUp] < floor)
            {
                st.FloorBlocked = true;
                Count("window-exhausted");
                return BuildDeadEnd(st, leaderSlot, _firstColumnOfGiven[windowStart],
                    DeadEndCause.SearchSpaceExhausted, priorComposed);
            }

            Count("window-backup");
            int keepTo = _firstColumnOfGiven[backedUp];
            RetractFrom(st, leader, keepTo);
            RetractFrom(st, follower, keepTo);
            // The backed-up window is a fresh attempt: what was tried at the
            // window we are abandoning no longer constrains it.
            triedAtWindowStart.Remove(windowStart);
            proposedSequences.Remove(windowStart);
            windowStart = backedUp;
            proposals = 0;
            return null;
        }

        /// <summary>How many given notes of the window, counting from its start,
        /// the follower can fill. It tries the whole window first and then
        /// shorter prefixes, so "solved the first two of three" is a real
        /// outcome rather than all-or-nothing (C10-3/7). On return the standing
        /// state holds exactly the prefix reported.</summary>
        private int FollowerFit(PhaseState st, int local, int windowStart, int windowLength)
        {
            for (int length = windowLength; length >= 1; length--)
            {
                int depth = st.Trail.Count;
                if (WriteRange(st, local,
                        _firstColumnOfGiven[windowStart],
                        _firstColumnOfGiven[windowStart + length], excluded: null))
                    return length;
                UnwindTo(st, depth);
            }
            return 0;
        }

        /// <summary>Writes one voice's slots across a column range, backtracking
        /// inside the range only. True when the whole range is filled; on false
        /// the range is left as the search abandoned it, and the caller unwinds.
        /// <paramref name="excluded"/> removes pitches from the FIRST decision
        /// of the range, which is how VaryTheFirstNote forces a new proposal.</summary>
        private bool WriteRange(PhaseState st, int local, int from, int to, ISet<int>? excluded)
        {
            int slot = st.Voices[local];
            int baseDepth = st.Trail.Count;
            int col = FirstStartAtOrAfter(slot, from);
            bool first = true;

            while (col < to)
            {
                // The offer is the ranked list's front (2026-11-06): the
                // exclusion filters that front, as it filtered the copied prefix.
                var candidates = Enumerate(st, local, col, out _, out int offered, new List<(int Pitch, double Rank)>());
                if (first && excluded is { Count: > 0 })
                {
                    candidates = candidates.Take(offered).Where(c => !excluded.Contains(c.Pitch)).ToList();
                    offered = candidates.Count;
                }
                first = false;

                var decision = new Decision
                {
                    Voice = slot,
                    Onset = col,
                    Candidates = candidates,
                    CandidateLimit = offered,
                    Phrase = _columns[col].Phrase,
                };
                int tryIdx = 0;

                while (true)
                {
                    if (TryPlace(st, local, decision, ref tryIdx))
                    {
                        col = _nextStart[slot][col];
                        break;
                    }
                    var resume = PopToResumableWithin(st, baseDepth);
                    if (resume is null) return false;
                    decision = resume;
                    col = resume.Onset;
                    tryIdx = resume.ChoiceIdx + 1;
                }
            }
            return true;
        }

        /// <summary>Resumes a range the voice has already filled: pops its
        /// deepest resumable decision and carries the search forward from there.
        /// This is VaryTheLastNoteFirst — the last note moves first, earlier
        /// notes are kept while they can be.</summary>
        private bool ResumeRange(PhaseState st, int local, int from, int to, int baseDepth)
        {
            int slot = st.Voices[local];
            var resume = PopToResumableWithin(st, baseDepth);
            if (resume is null) return false;

            var decision = resume;
            int col = resume.Onset;
            int tryIdx = resume.ChoiceIdx + 1;

            while (true)
            {
                if (TryPlace(st, local, decision, ref tryIdx))
                {
                    col = _nextStart[slot][col];
                    if (col >= to) return true;
                    var candidates = Enumerate(st, local, col, out _, out int offered, new List<(int Pitch, double Rank)>());
                    decision = new Decision
                    {
                        Voice = slot,
                        Onset = col,
                        Candidates = candidates,
                        CandidateLimit = offered,
                        Phrase = _columns[col].Phrase,
                    };
                    tryIdx = 0;
                    continue;
                }
                var next = PopToResumableWithin(st, baseDepth);
                if (next is null) return false;
                decision = next;
                col = next.Onset;
                tryIdx = next.ChoiceIdx + 1;
            }
        }

        /// <summary>Pops the trail no further than <paramref name="baseDepth"/>,
        /// returning the first decision with an untried candidate. The seam
        /// floor and the visit cap still apply — the negotiation searches inside
        /// the same allowances as everything else.</summary>
        private Decision? PopToResumableWithin(PhaseState st, int baseDepth)
        {
            int floor = FloorOnset(st);
            while (st.Trail.Count > baseDepth)
            {
                var d = st.Trail[^1];
                st.Trail.RemoveAt(st.Trail.Count - 1);
                Undo(st, d);

                int local = st.Voices.IndexOf(d.Voice);
                if (d.ChoiceIdx + 1 >= d.CandidateLimit) st.Exhausts[local][d.Onset]++;
                if (d.Onset < floor) { st.FloorBlocked = true; continue; }
                if (st.Visits[local][d.Onset] >= _limits.MaxVisitsPerDecisionPoint)
                { st.VisitBlocked = true; continue; }
                if (d.ChoiceIdx + 1 < d.CandidateLimit) return d;
            }
            return null;
        }

        /// <summary>Pops the trail back to a depth, retracting each decision.</summary>
        private void UnwindTo(PhaseState st, int depth)
        {
            while (st.Trail.Count > depth)
            {
                var d = st.Trail[^1];
                st.Trail.RemoveAt(st.Trail.Count - 1);
                Undo(st, d);
            }
        }

        /// <summary>Retracts one voice's decisions at or after a column, leaving
        /// every other decision standing. Trail order is preserved.</summary>
        private void RetractFrom(PhaseState st, int local, int fromColumn)
        {
            int slot = st.Voices[local];
            for (int i = st.Trail.Count - 1; i >= 0; i--)
            {
                var d = st.Trail[i];
                if (d.Voice != slot || d.Onset < fromColumn) continue;
                st.Trail.RemoveAt(i);
                Undo(st, d);
            }
        }

        /// <summary>The leader's proposal for a window, as a comparable key.</summary>
        private string ProposalKey(PhaseState st, int local, int from, int to)
        {
            int slot = st.Voices[local];
            var pitches = new List<int>();
            for (int c = from; c < to; c++)
                if (_startsHere[slot][c] && st.Assignment[local][c] is int p) pitches.Add(p);
            return string.Join(",", pitches);
        }

        /// <summary>The first column at or after <paramref name="from"/> where
        /// this voice begins a note.</summary>
        private int FirstStartAtOrAfter(int slot, int from)
            => from >= _columns.Length ? _columns.Length
             : _startsHere[slot][from] ? from
             : _nextStart[slot][from];
    }
}
