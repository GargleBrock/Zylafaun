using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;

namespace Zylafaun.Services.Generators.Counterpoint.Form
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C111 (2026-11-04): a cadence inside a point of imitation (C109)
    // whose closing tones would clash with a soggetto tone a voice is stating
    // at its arrival is MOVED — the boundary between its stretch and the next
    // shifts a semibreve at a time, earlier or later, as far as the stretches
    // allow — to the nearest place where the soggetto sounds well with it,
    // still made by two voices, and no other cadence of the piece is worse.
    // Where no such place exists, the clashing voice ENDS ITS STATEMENT just
    // before the arrival and sings on freely. The cadence's degree stays as
    // drawn (Palestrina's cadences inside a point stand on the final as often
    // as his others, 24.5% against 26.0%); the entries stay as drawn. Measured
    // before building (`Design, etc\MOVING_INNER_CADENCES_PLAN.md` §7): of 116
    // clashing cadences in 94 pieces, 72 clear at one semibreve, 8 at two, 5 at
    // three, 2 at four or more; 29 have no place, 18 of them walled in between
    // the first stretch's floor and the next stretch's minimum. The moves
    // change 11% of the stretches' lengths and move the whole slightly toward
    // Palestrina's spacing of structural cadences.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>C111: fits the cadences inside a point clear of the soggetto
    /// tones stated at their arrivals.</summary>
    public static class InnerCadenceFitting
    {
        /// <summary>The move pass's counts, for the Inspector line.</summary>
        public readonly record struct Summary(
            int Interior, int Clashing, int MovedOne, int MovedTwo, int MovedThreeOrMore, int Unmoved);

        /// <summary>The planner of record for a candidate scaffold: the cadence
        /// plans AFTER the C109 release and the imitation plans, made from the
        /// scaffold and its phrases exactly as the solve's first attempt makes
        /// them.</summary>
        public delegate (IReadOnlyList<CadencePlanEntry> Cadences, IReadOnlyList<ImitationPlanEntry> Imitation)
            PlanAll(IReadOnlyList<VoiceEvent> scaffold, IReadOnlyList<(ulong Start, ulong End)> phrases);

        /// <summary>A stretch is at least two semibreves (C109's floor: its
        /// cadence needs its penultimate and closing notes in its own phrase).</summary>
        public const int MinStretchSemibreves = 2;

        /// <summary>Does the soggetto tone sound a second, seventh or tritone
        /// against the closing tone, or a fourth whose lower tone is the lowest
        /// tone sounding there?</summary>
        private static bool Dissonant(int soggettoTone, int closingTone, int lowest)
        {
            int ic = Math.Abs(soggettoTone - closingTone) % 12;
            if (ic is 1 or 2 or 6 or 10 or 11) return true;
            return ic == 5 && Math.Min(soggettoTone, closingTone) == lowest;
        }

        /// <summary>The entries stating a soggetto tone at
        /// <paramref name="arrivalGiven"/> (struck with the arrival, attack 0)
        /// that would sound a dissonance against a closing tone of a voice
        /// making <paramref name="cadence"/>: a second, seventh or tritone, or
        /// a fourth above the lowest of the tones struck there. Empty when the
        /// cadence has no plan, no closing tone, or no soggetto tone is stated
        /// at its arrival.</summary>
        public static List<(ImitationPlanEntry Point, ImitationEntry Entry)> ClashingStatements(
            CadencePlanEntry? cadence, IReadOnlyList<ImitationPlanEntry> imitation, int arrivalGiven)
        {
            var result = new List<(ImitationPlanEntry, ImitationEntry)>();
            if (cadence is null || arrivalGiven < 0) return result;
            var stated = new List<(ImitationPlanEntry Point, ImitationEntry Entry, int Pitch)>();
            foreach (var point in imitation)
                foreach (var entry in point.Entries)
                    foreach (var pin in entry.Pins)
                        if (pin.GivenIndex == arrivalGiven && pin.AttackOrdinal == 0 && pin.StatementTone)
                            stated.Add((point, entry, pin.Pitch));
            if (stated.Count == 0) return result;
            var busy = stated.Select(s => s.Entry.Slot).ToHashSet();
            var closing = cadence.Voices.Where(v => !busy.Contains(v.Slot))
                .SelectMany(v => v.Pins.Where(p => p.ClosingTone).Select(p => p.Pitch)).ToList();
            if (closing.Count == 0) return result;
            int lowest = Math.Min(closing.Min(), stated.Min(s => s.Pitch));
            foreach (var (point, entry, pitch) in stated)
                if (closing.Any(t => Dissonant(pitch, t, lowest)))
                    result.Add((point, entry));
            return result;
        }

        /// <summary>The plan with the boundary after stretch
        /// <paramref name="boundary"/> of point <paramref name="point"/> moved
        /// <paramref name="semibreves"/> (positive = later), its scaffold and
        /// phrases; null when the point has no such boundary, a stretch would
        /// fall under two semibreves, or the first stretch could no longer
        /// hold its soggetto and a close. The point's length, every scaffold
        /// note's number and every close's tone are unchanged.</summary>
        public static (FormPlan Plan, IReadOnlyList<VoiceEvent> Events, IReadOnlyList<(ulong Start, ulong End)> Phrases)?
            MoveBoundary(FormPlan plan, ModeContext mode, int point, int boundary, int semibreves)
        {
            if (point < 0 || point >= plan.Points.Count || semibreves == 0) return null;
            var pt = plan.Points[point];
            if (pt.Spans is not { Count: > 1 } sp || boundary < 0 || boundary + 1 >= sp.Count) return null;
            int a = sp[boundary].Semibreves + semibreves, b = sp[boundary + 1].Semibreves - semibreves;
            if (a < MinStretchSemibreves || b < MinStretchSemibreves) return null;
            var spans = sp.ToList();
            spans[boundary] = spans[boundary] with { Semibreves = a };
            spans[boundary + 1] = spans[boundary + 1] with { Semibreves = b };
            var points = plan.Points.ToList();
            points[point] = pt with { Spans = spans };
            var moved = new FormPlan(points);
            try
            {
                var (events, phrases) = FormPlanScaffoldEmitter.Emit(moved, mode);
                return (moved, events, phrases);
            }
            catch (ArgumentException) { return null; }
        }

        /// <summary>The last scaffold note of each phrase (−1 = none).</summary>
        public static int[] LastGivenOf(IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong Start, ulong End)> phrases)
        {
            var last = new int[phrases.Count];
            for (int q = 0; q < last.Length; q++) last[q] = -1;
            for (int g = 0; g < cf.Count; g++)
                for (int q = phrases.Count - 1; q >= 0; q--)
                    if ((ulong)cf[g].StartChronons >= phrases[q].Start) { last[q] = g; break; }
            return last;
        }

        private enum State { Clear, Clash, Dropped }

        private static State[] States(
            IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong Start, ulong End)> phrases,
            (IReadOnlyList<CadencePlanEntry> Cadences, IReadOnlyList<ImitationPlanEntry> Imitation) plans)
        {
            var lastOf = LastGivenOf(cf, phrases);
            var states = new State[phrases.Count];
            for (int q = 0; q < phrases.Count; q++)
            {
                var cad = plans.Cadences.FirstOrDefault(c => c.Phrase == q);
                states[q] = cad is null ? State.Dropped
                    : ClashingStatements(cad, plans.Imitation, lastOf[q]).Count > 0 ? State.Clash
                    : State.Clear;
            }
            return states;
        }

        /// <summary>No cadence but <paramref name="q"/> gains a clash or loses
        /// its plan.</summary>
        private static bool NoneWorse(State[] before, State[] after, int q)
        {
            for (int i = 0; i < before.Length && i < after.Length; i++)
            {
                if (i == q) continue;
                if (before[i] == State.Clear && after[i] == State.Clash) return false;
                if (before[i] != State.Dropped && after[i] == State.Dropped) return false;
            }
            return true;
        }

        /// <summary>Which way to try first at each distance — a seeded draw per
        /// cadence (nothing in the corpus says which way a cadence "moves").</summary>
        private static int[] Directions(long seed, int phrase)
        {
            ulong z = (ulong)seed + 0xC111C111A5A5A5A5UL * (ulong)(phrase + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 63) == 0 ? new[] { -1, 1 } : new[] { 1, -1 };
        }

        /// <summary>C111, the move pass: each cadence inside a point whose
        /// arrival clashes with a stated soggetto tone is moved, in phrase
        /// order, to the nearest place — one semibreve at a time, the first
        /// direction a seeded draw, as far as the stretches allow — where it is
        /// clear, still made, and no other cadence is worse. Returns the plan,
        /// scaffold and phrases to solve from (the inputs themselves when
        /// nothing moved) and the counts.</summary>
        public static (FormPlan Plan, IReadOnlyList<VoiceEvent> Events, IReadOnlyList<(ulong Start, ulong End)> Phrases, Summary Summary)
            Fit(FormPlan plan, ModeContext mode, long seed,
                IReadOnlyList<VoiceEvent> events, IReadOnlyList<(ulong Start, ulong End)> phrases,
                PlanAll planAll)
        {
            var pointOfPhrase = FormPlanScaffoldEmitter.PointOfPhrase(plan);
            var firstPhraseOf = new Dictionary<int, int>();
            for (int q = 0; q < pointOfPhrase.Length; q++) firstPhraseOf.TryAdd(pointOfPhrase[q], q);
            bool Interior(int q) => q + 1 < pointOfPhrase.Length && pointOfPhrase[q + 1] == pointOfPhrase[q];

            var cur = plan;
            var curEvents = events;
            var curPhrases = phrases;
            var curStates = States(events, phrases, planAll(events, phrases));
            int interior = 0, clashing = 0, one = 0, two = 0, more = 0, unmoved = 0;
            for (int q = 0; q < curPhrases.Count; q++)
            {
                if (!Interior(q)) continue;
                interior++;
                if (curStates[q] != State.Clash) continue;
                clashing++;
                int p = pointOfPhrase[q], k = q - firstPhraseOf[p];
                bool found = false;
                var legal = new Dictionary<int, bool> { [-1] = true, [1] = true };
                var directions = Directions(seed, q);
                for (int d = 1; (legal[-1] || legal[1]) && !found; d++)
                    foreach (int sign in directions)
                    {
                        if (!legal[sign]) continue;
                        var moved = MoveBoundary(cur, mode, p, k, sign * d);
                        if (moved is null) { legal[sign] = false; continue; }
                        var states = States(moved.Value.Events, moved.Value.Phrases,
                            planAll(moved.Value.Events, moved.Value.Phrases));
                        if (states[q] != State.Clear || !NoneWorse(curStates, states, q)) continue;
                        (cur, curEvents, curPhrases, curStates) =
                            (moved.Value.Plan, moved.Value.Events, moved.Value.Phrases, states);
                        if (d == 1) one++; else if (d == 2) two++; else more++;
                        found = true;
                        break;
                    }
                if (!found) unmoved++;
            }
            return (cur, curEvents, curPhrases, new Summary(interior, clashing, one, two, more, unmoved));
        }

        /// <summary>C111, the fallback: at each cadence inside a point whose
        /// arrival still clashes with a stated soggetto tone, the clashing voice
        /// ends its statement just before the arrival — its pins and prescribed
        /// shapes from the arrival note on are removed, and it sings on freely.
        /// A statement whose FIRST tone is the clashing one cannot end before
        /// it begins and is left as planned (<paramref name="leftFirstTone"/>).
        /// Runs after the C109 release, which has already taken the cadence
        /// role from the stating voice.</summary>
        public static IReadOnlyList<ImitationPlanEntry> EndStatementsAtClashingCloses(
            IReadOnlyList<CadencePlanEntry> cadences,
            IReadOnlyList<ImitationPlanEntry> imitation,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            ImitationPointLayout layout,
            out int ended, out int leftFirstTone)
        {
            ended = 0; leftFirstTone = 0;
            if (imitation.Count == 0 || cadences.Count == 0) return imitation;
            var lastOf = LastGivenOf(cf, phrases);
            List<ImitationPlanEntry>? edited = null;
            for (int q = 0; q < phrases.Count; q++)
            {
                bool interior = q + 1 < layout.PointOfPhrase.Count
                    && layout.PointOfPhrase[q + 1] == layout.PointOfPhrase[q];
                if (!interior || lastOf[q] < 0) continue;
                int arrival = lastOf[q];
                var current = (IReadOnlyList<ImitationPlanEntry>?)edited ?? imitation;
                var clashing = ClashingStatements(cadences.FirstOrDefault(c => c.Phrase == q), current, arrival);
                foreach (var (point, entry) in clashing)
                {
                    if (entry.EntryGivenIndex >= arrival) { leftFirstTone++; continue; }
                    edited ??= imitation.ToList();
                    int pi = edited.IndexOf(point);
                    if (pi < 0) pi = edited.FindIndex(x => x.Phrase == point.Phrase && x.FirstGivenIndex == point.FirstGivenIndex);
                    if (pi < 0) continue;
                    var entries = edited[pi].Entries.ToList();
                    int ei = entries.IndexOf(entry);
                    if (ei < 0) continue;
                    entries[ei] = entry with
                    {
                        Pins = entry.Pins.Where(p => p.GivenIndex < arrival).ToList(),
                        Shapes = entry.Shapes.Where(s => s.GivenIndex < arrival).ToList(),
                    };
                    edited[pi] = edited[pi] with { Entries = entries };
                    ended++;
                }
            }
            return edited ?? imitation;
        }
    }
}
