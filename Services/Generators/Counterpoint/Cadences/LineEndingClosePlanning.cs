using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C179 (2026-12-07), AN EXPERIMENT ON ITS OWN SWITCH, his "Yes, implement that"
    /// to "a close planned at each line ending, with a second voice given the opposite
    /// step": the values of the plan. <paramref name="PlannedShare"/> is the share of the
    /// line endings at which a close is planned where one can be (0 = none: the switch);
    /// <paramref name="SuspendedShare"/> the share of the planned closes that stage the
    /// suspension in the rising voice; <paramref name="DegreeShares"/> the arrival tone's
    /// share by its degree over the mode's final (the final, 2, 3, 4, 5, 6, 7),
    /// Palestrina's for the piece's mode.
    /// </summary>
    public sealed record LineEndingCloseOptions(double PlannedShare, double SuspendedShare, IReadOnlyList<double> DegreeShares);

    /// <summary>
    /// Ruling C179: Palestrina's closes at a line's ending, measured on his 499 four-voice
    /// movements (the scratch probe <c>Audit1207Probe</c>, section 3; a close is the corpus
    /// tool's: two voices coming by step from opposite sides onto one pitch name, the
    /// evaded figures not counted). Of his 7,494 line endings before a rest of a semibreve
    /// or more the ending voice is one of the two stepping voices in 3,027 (40.4%).
    /// </summary>
    public static class LineEndingCloseShares
    {
        /// <summary>The share of his closes in which the ENDING voice is the one that rises,
        /// by its place: the top voice (569 of 830 with a stepping partner), an inner voice
        /// (526 of 1,121), the lowest voice (155 of 954).</summary>
        public static readonly double[] EndingVoiceRises = { 0.686, 0.469, 0.162 };

        /// <summary>The share of his closes at a line's ending that hold a suspension in the
        /// rising voice (a seventh resolving to a sixth 41.6%, a second resolving to a
        /// third 12.7%, a fourth resolving to a third over a leaping lowest voice 4.0%).</summary>
        public const double Suspended = 0.583;

        /// <summary>Which voice the stepping partner is, by the ending voice's place
        /// (rows: the top voice, an inner voice, the lowest voice ends; columns: the
        /// partner is the top voice, an inner voice, the lowest voice). An inner partner's
        /// share is for all inner voices together.</summary>
        public static readonly double[][] PartnerByPlace =
        {
            new[] { 0.0, 76.4, 18.1 },
            new[] { 44.4, 17.1, 32.6 },
            new[] { 18.4, 81.2, 0.0 },
        };

        /// <summary>How the two voices stand at the arrival: the rising voice an octave
        /// above the falling one, the two in unison, the rising voice an octave below,
        /// the rising voice two octaves above.</summary>
        public const double RiserAnOctaveAbove = 74.0, Unison = 18.0, RiserAnOctaveBelow = 7.5, RiserTwoOctavesAbove = 1.5;

        /// <summary>The share of his stepping partners that sing on after the arrival whose
        /// arrival note is a semibreve or longer (the others: a minim or shorter).</summary>
        public const double PartnerArrivalWholeBar = 0.57;

        /// <summary>The share of his stepping voices whose note before the step is a
        /// semibreve or longer (the ending voice 47.8%, its partner 43.6%; nearly all the
        /// others a minim).</summary>
        public const double NoteBeforeWholeBar = 0.46;

        /// <summary>The arrival tone by its degree over the final (the final, 2, 3, 4, 5, 6,
        /// 7), all his four-voice movements together.</summary>
        public static readonly double[] DegreesAllModes = { 36.5, 6.2, 7.0, 13.3, 27.0, 5.2, 4.8 };
    }

    /// <summary>
    /// Ruling C179 (2026-12-07), AN EXPERIMENT ON ITS OWN SWITCH: a close PLANNED at a
    /// voice's line ending (its last bar before a rest of whole bars). His finding on
    /// check 4 of the list of 2026-12-06 ("the last notes of lines before a rest don't
    /// always sound like musically cogent places for the melody to stop"), ruling C178's
    /// measurement (a price on the last note moves every figure part of the way and no
    /// further: the endings left are forced, the voices generated later having few notes
    /// to choose from) and his order on the step named there: "Yes, implement that."
    /// <para>For a line ending the planner chooses a second voice that sings through the
    /// bar before and the ending's bar, gives one of the two the step up onto the arrival
    /// tone and the other the step down onto the same pitch name, and hands the search
    /// their tones as a cadence plan of its own kind
    /// (<see cref="CadencePlanEntry.LineEnding"/>): the search then knows the partner's
    /// tones before it generates either voice, whichever it generates first. Each choice
    /// is drawn at Palestrina's share (<see cref="LineEndingCloseShares"/>): which of the
    /// two rises, by the ending voice's place; which voice the partner is; how the two
    /// stand at the arrival; the arrival tone's degree, by mode; the length of each
    /// voice's note before its step; and whether the rising voice is suspended (the
    /// arrival tone prepared on the weak minim two bars before, held over the falling
    /// voice's note before its last, resolved down a step on the weak minim, then the
    /// arrival), the form of 58% of his closes there.</para>
    /// <para>Where the phrase's own cadence plan already gives a voice a step into the
    /// ending's bar (the voice that rises onto the phrase's closing tone), no second pair
    /// is planned: ONE voice is given the step opposite to it. That is the ending voice
    /// where it is free, or a second voice where the ending voice is the one the cadence
    /// plan holds.</para>
    /// <para>The semitone: the rising voice comes from a semitone below the arrival tone
    /// (raised where the mode has a whole tone there), except to a tone the mode closes on
    /// by the semitone from above (E with F), where it rises a whole tone and the falling
    /// voice comes down the semitone (ruling C170's test).</para>
    /// <para>The planner is a PURE function of its arguments (ruling D78). It plans last
    /// of all and keeps clear of every other plan: a voice with a planned tone, a
    /// prescribed rhythm, a statement of the soggetto, a planned suspension figure or a
    /// chordal block in the bars it would need is not used, and no planned tone of a close
    /// sounds a second, a seventh or a tritone against a tone another plan fixes in the
    /// same bar.</para>
    /// </summary>
    public static class LineEndingClosePlanner
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>Test switch, null in production: told, for every line ending the
        /// planner reads, what it planned or why it planned nothing. Per thread.</summary>
        [ThreadStatic] internal static Action<string>? ProbeTrace;

        /// <summary>What the planner made of a piece's line endings.
        /// <paramref name="Planned"/> counts every close planned;
        /// <paramref name="AnsweringThePhrasesClose"/> those of them in which one voice is
        /// given the step opposite to a step the phrase's own cadence plan holds;
        /// <paramref name="AlreadyClosed"/> the line endings where that plan holds both
        /// steps already.</summary>
        public sealed record Tally(
            int LineEndings, int NotDrawn, int Planned, int Suspended, int TwoLinesEndTogether,
            int AnsweringThePhrasesClose, int AlreadyClosed,
            int VoiceHeldByAnotherPlan, int NoPartnerFree, int NoToneFits);

        /// <summary>The planned closes and the count of what was planned and what not.</summary>
        public sealed record Result(IReadOnlyList<CadencePlanEntry> Closes, Tally Tally);

        private static int Mod12(int v) => ((v % 12) + 12) % 12;

        // A second, a seventh or a tritone; and a fourth, which is a dissonance wherever its
        // lower tone is the lowest note sounding (not known when the plan is made).
        private static bool Clash(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 5 or 6 or 10 or 11;

        /// <summary>A number from 0 to 1 drawn from the seed and three numbers of the
        /// place alone, so that one line ending's draws never move another's.</summary>
        internal static double Roll(long seed, int given, int slot, int which)
        {
            unchecked
            {
                ulong z = (ulong)seed + 0xC179UL * 0x9E3779B97F4A7C15UL
                    + (ulong)(given + 1) * 0xD6E8FEB86659FD93UL + (ulong)(slot + 1) * 0xA0761D6478BD642FUL
                    + (ulong)(which + 1) * 0xE7037ED1A0B428DBUL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) * (1.0 / (1UL << 53));
            }
        }

        /// <summary>The degree (0 the final to 6 the seventh) of a pitch over the final.</summary>
        internal static int DegreeIndex(int pitch, int final) => Mod12(pitch - final) switch
        {
            0 => 0, 1 or 2 => 1, 3 or 4 => 2, 5 or 6 => 3, 7 => 4, 8 or 9 => 5, _ => 6,
        };

        /// <summary>The steps of a close onto <paramref name="arrivalPc"/> in this mode: how
        /// far below it the rising voice comes from, and how far above it the falling
        /// voice. Null where the mode has no tone a step above it.</summary>
        internal static (int Below, int Above)? StepsOnto(int arrivalPc, ModeContext mode)
        {
            // A tone the mode closes on by the semitone from above: a whole tone up, a
            // semitone down. Elsewhere: a semitone up (raised where the mode has none), and
            // the mode's own tone down, a whole tone where the mode has it.
            if (mode.TakesNoRaisedLeadingTone(arrivalPc))
                return mode.IsInMode(arrivalPc - 2) ? (2, 1) : null;
            // Only a semitone above it: no close (two semitones in one close are not his,
            // 0 of 3,027).
            if (!mode.IsInMode(arrivalPc + 2)) return null;
            // A mode that takes no raised tones: the mode's own tone below.
            if (!mode.AllowFicta && !mode.IsInMode(arrivalPc - 1))
                return mode.IsInMode(arrivalPc - 2) ? (2, 2) : null;
            return (1, 2);
        }

        /// <summary>The step that answers a step another plan holds: how far from the
        /// arrival tone the answering voice comes, on the other side. A semitone is
        /// answered by a whole tone; a whole tone by the mode's semitone on the other side
        /// where it has one, else by its whole tone. 0 = the mode has no such tone.</summary>
        internal static int AnsweringStep(int arrivalPc, bool answerFalls, int heldStep, ModeContext mode)
        {
            int side = answerFalls ? 1 : -1;
            if (heldStep == 1) return mode.IsInMode(arrivalPc + side * 2) ? 2 : 0;
            if (mode.IsInMode(arrivalPc + side) && !mode.IsInMode(arrivalPc + side * 2)) return 1;
            return mode.IsInMode(arrivalPc + side * 2) ? 2 : mode.IsInMode(arrivalPc + side) ? 1 : 0;
        }

        /// <summary>A step into a bar that the phrase's own cadence plan gives a voice.</summary>
        private readonly record struct HeldStep(int Slot, int From, int To, bool Suspended)
        {
            public bool Rises => To > From;
        }

        private sealed record Tones(int Rises, int Falls, int RiserArrival, int FallerArrival, int Below, int Above, bool Suspended);

        /// <summary>
        /// The closes planned at the line endings of one piece. <paramref name="cf"/> is the
        /// given melody the bars are counted by; the plans are those already made for the
        /// piece (any may be null). <paramref name="userRestGiven"/>: per voice, the given
        /// notes at which the user's own notes stand in its place (the voice rests there).
        /// </summary>
        public static Result Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            IReadOnlyList<CadencePlanEntry>? cadencePlans,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans,
            IReadOnlyList<Suspensions.SuspensionFigurePlan>? suspensionFigures,
            IReadOnlyList<Texture.ChordalBlockPlan>? chordalBlocks,
            IReadOnlyList<IReadOnlyCollection<int>?>? userRestGiven,
            LineEndingCloseOptions options,
            long seed)
        {
            var none = new Result(Array.Empty<CadencePlanEntry>(), new Tally(0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
            if (cf is null || freeSlots is null || cf.Count < 2 || freeSlots.Count < 2 || options.PlannedShare <= 0) return none;
            int n = cf.Count, voices = freeSlots.Count;

            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var phraseOf = new int[n];
            for (int g = 0; g < n; g++) phraseOf[g] = PhraseOf(cf[g].StartChronons);
            bool IsPhraseLast(int g) => g == n - 1 || phraseOf[g + 1] != phraseOf[g];
            bool Abuts(int g) => g + 1 < n && cf[g].StartChronons + cf[g].LengthChronons == cf[g + 1].StartChronons;
            bool WholeBar(int g) => g >= 0 && g < n && cf[g].LengthChronons == Semibreve && cf[g].StartChronons % Semibreve == 0;
            int GivenAt(long time)
            {
                int at = 0;
                for (int g = 0; g < n; g++)
                    if (cf[g].StartChronons <= time) at = g; else break;
                return at;
            }

            // ── Where each voice rests (the search's own removals) and where another plan holds it ──
            var removed = new HashSet<int>[voices];
            var held = new HashSet<int>[voices];
            var halfRest = new HashSet<int>[voices];
            for (int v = 0; v < voices; v++) { removed[v] = new(); held[v] = new(); halfRest[v] = new(); }
            // The tones other plans fix, by given note: no tone of a close may clash with one.
            var fixedTones = new List<(int Slot, int Pitch)>[n];
            void Fix(int slot, int given, int pitch)
            {
                if (given < 0 || given >= n) return;
                (fixedTones[given] ??= new()).Add((slot, pitch));
            }
            bool In(int slot) => slot >= 0 && slot < voices;
            // The steps the phrases' own cadence plans hold, by the bar they arrive in.
            var heldSteps = new List<HeldStep>?[n];
            var cadencePinnedAt = new bool[n];

            if (cadencePlans is not null)
                foreach (var entry in cadencePlans)
                    foreach (var vp in entry.Voices)
                    {
                        if (!In(vp.Slot)) continue;
                        foreach (var sh in vp.Shapes) held[vp.Slot].Add(sh.GivenIndex);
                        foreach (var pin in vp.Pins)
                        {
                            held[vp.Slot].Add(pin.GivenIndex);
                            Fix(vp.Slot, pin.GivenIndex, pin.Pitch);
                            if (pin.GivenIndex >= 0 && pin.GivenIndex < n) cadencePinnedAt[pin.GivenIndex] = true;
                        }
                        if (vp.RestGiven is { } silent) foreach (int g in silent) removed[vp.Slot].Add(g);
                        // The voice's closing tone and the tone it comes from: its last
                        // planned tone in the bar before.
                        foreach (var close in vp.Pins)
                        {
                            if (!close.ClosingTone || close.GivenIndex < 1 || close.GivenIndex >= n) continue;
                            PlannedPitch? before = null;
                            foreach (var pin in vp.Pins)
                                if (pin.GivenIndex == close.GivenIndex - 1
                                    && (before is null || pin.AttackOrdinal < 0
                                        || (before.Value.AttackOrdinal >= 0 && pin.AttackOrdinal > before.Value.AttackOrdinal)))
                                    before = pin;
                            if (before is { } from && Math.Abs(close.Pitch - from.Pitch) is 1 or 2)
                                (heldSteps[close.GivenIndex] ??= new()).Add(
                                    new HeldStep(vp.Slot, from.Pitch, close.Pitch, vp.Device == CadenceDevice.Suspension));
                        }
                    }
            if (imitationPlans is not null)
                foreach (var point in imitationPlans)
                    foreach (var entry in point.Entries)
                    {
                        if (!In(entry.Slot)) continue;
                        foreach (var sh in entry.Shapes) held[entry.Slot].Add(sh.GivenIndex);
                        foreach (var pin in entry.Pins) { held[entry.Slot].Add(pin.GivenIndex); Fix(entry.Slot, pin.GivenIndex, pin.Pitch); }
                        foreach (var b in entry.BreathTones)
                        {
                            int at = GivenAt(b.StartChronons);
                            held[entry.Slot].Add(at);
                            Fix(entry.Slot, at, b.Pitch);
                        }
                        for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex && g < n; g++)
                            if (g >= 0) removed[entry.Slot].Add(g);
                        int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                        if (half >= 0 && half < n) halfRest[entry.Slot].Add(half);
                    }
            if (seamPlans is not null)
                foreach (var seam in seamPlans)
                {
                    foreach (int slot in seam.RestingSlots)
                        if (In(slot))
                            for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex && g < n; g++)
                                removed[slot].Add(g);
                    // A voice carried through a seam's gap on its closing tone keeps that tone.
                    foreach (var bridge in seam.Bridges)
                        if (In(bridge.Slot) && seam.GapEndChronons > seam.GapStartChronons)
                            held[bridge.Slot].Add(GivenAt(seam.GapStartChronons));
                }
            if (suspensionFigures is not null)
                foreach (var figure in suspensionFigures)
                {
                    if (In(figure.HeldSlot)) { held[figure.HeldSlot].Add(figure.GivenIndex); held[figure.HeldSlot].Add(figure.GivenIndex - 1); }
                    if (In(figure.StrikerSlot)) { held[figure.StrikerSlot].Add(figure.GivenIndex); held[figure.StrikerSlot].Add(figure.GivenIndex - 1); }
                }
            if (chordalBlocks is not null)
                foreach (var block in chordalBlocks)
                    for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
                        for (int v = 0; v < voices; v++) held[v].Add(g);
            if (userRestGiven is not null)
                for (int v = 0; v < voices && v < userRestGiven.Count; v++)
                    if (userRestGiven[v] is { } owned)
                        foreach (int g in owned) removed[v].Add(g);

            // ── The voices by register: 0 the top voice, 1 an inner voice, 2 the lowest ──
            var byCenter = Enumerable.Range(0, voices)
                .OrderByDescending(i => (freeSlots[i].Window.Lowest + freeSlots[i].Window.Highest) / 2.0).ThenBy(i => i).ToList();
            var rank = new int[voices];
            for (int r = 0; r < voices; r++) rank[byCenter[r]] = r;
            int Place(int slot) => rank[slot] == 0 ? 0 : rank[slot] == voices - 1 ? 2 : 1;
            int innerVoices = Math.Max(1, voices - 2);

            // ── The line endings: a voice's last bar before its rest of whole bars ──
            var endings = new List<(int Given, int Slot)>();
            for (int s = 0; s < voices; s++)
            {
                if (freeSlots[s].Species != SpeciesLevel.Florid) continue;
                foreach (int rested in removed[s])
                {
                    int g = rested - 1;
                    if (g < 0 || removed[s].Contains(g) || !Abuts(g)) continue;
                    endings.Add((g, s));
                }
            }
            endings = endings.OrderBy(e => e.Given).ThenBy(e => rank[e.Slot]).ToList();

            bool SingsFreely(int slot, int g) => g >= 0 && g < n && !removed[slot].Contains(g) && !held[slot].Contains(g)
                && !halfRest[slot].Contains(g) && freeSlots[slot].Species == SpeciesLevel.Florid;

            int notDrawn = 0, planned = 0, suspendedCount = 0, together = 0, answering = 0, alreadyClosed = 0;
            int heldByPlan = 0, noPartner = 0, noTone = 0;
            var closes = new List<CadencePlanEntry>();
            var done = new HashSet<(int Given, int Slot)>();

            foreach (var (g, s) in endings)
            {
                if (done.Contains((g, s))) continue;
                string where = $"bar {cf[g].StartChronons / Semibreve + 1}, {freeSlots[s].Name}";
                if (Roll(seed, g, s, 0) >= options.PlannedShare)
                {
                    notDrawn++;
                    ProbeTrace?.Invoke($"{where}: not drawn");
                    continue;
                }
                // The bar before and the ending's bar: two whole bars of one phrase.
                if (g < 1 || !WholeBar(g) || !WholeBar(g - 1) || !Abuts(g - 1) || phraseOf[g - 1] != phraseOf[g])
                {
                    heldByPlan++;
                    ProbeTrace?.Invoke($"{where}: not planned, the ending's bar and the bar before are not two whole bars of one phrase");
                    continue;
                }

                // ── The steps the phrase's own cadence plan holds into this bar ──
                var here = heldSteps[g];
                HeldStep? own = null, lead = null;
                bool pairHeld = false;
                if (here is not null)
                {
                    foreach (var step in here)
                    {
                        if (step.Slot == s) own = step;
                        foreach (var other in here)
                            if (other.Slot != step.Slot && other.Rises != step.Rises && Mod12(other.To - step.To) == 0) pairHeld = true;
                    }
                    // The step a free ending voice answers: the rising one first.
                    foreach (var step in here)
                        if (step.Slot != s && (lead is null || (step.Rises && !lead.Value.Rises))) lead = step;
                }
                if (pairHeld)
                {
                    alreadyClosed++;
                    ProbeTrace?.Invoke($"{where}: nothing to plan, the phrase's own cadence plan holds both steps there");
                    continue;
                }

                // ── The ending voice holds a step of the phrase's plan: a second voice answers it ──
                if (own is { } ownStep)
                {
                    var answerers = Partners(s, g, needsBarBefore: true);
                    if (answerers.Count == 0)
                    {
                        noPartner++;
                        ProbeTrace?.Invoke($"{where}: not planned, the voice steps onto the phrase's closing tone and no second voice is free to answer it");
                        continue;
                    }
                    (int Arrival, int Before)? answer = null;
                    int answerer = -1;
                    bool answererEndsToo = false;
                    foreach (var (p, endsToo) in answerers)
                    {
                        answer = AnswerFor(p, ownStep, g);
                        if (answer is not null) { answerer = p; answererEndsToo = endsToo; break; }
                    }
                    if (answer is not { } found)
                    {
                        noTone++;
                        ProbeTrace?.Invoke($"{where}: not planned, no second voice's range holds the answering step clear of the tones other plans fix");
                        continue;
                    }
                    Emit(g, new[]
                    {
                        Part(answerer, !ownStep.Rises, found.Arrival, found.Before, suspended: false,
                            ends: answererEndsToo, g, arrivalWholeBar: Roll(seed, g, s, 3) < LineEndingCloseShares.PartnerArrivalWholeBar,
                            beforeWholeBar: !ownStep.Suspended && Roll(seed, g, answerer, 4) < LineEndingCloseShares.NoteBeforeWholeBar),
                    }, found.Arrival);
                    done.Add((g, s));
                    if (answererEndsToo) { done.Add((g, answerer)); together++; }
                    planned++; answering++;
                    ProbeTrace?.Invoke($"{where}: PLANNED, {freeSlots[answerer].Name} answers its step of the phrase's close: "
                        + $"{(ownStep.Rises ? "falls" : "rises")} onto {found.Arrival} from {found.Before}");
                    continue;
                }

                // ── The ending voice itself must be free in the two bars ──
                if (held[s].Contains(g) || !SingsFreely(s, g - 1))
                {
                    heldByPlan++;
                    ProbeTrace?.Invoke($"{where}: not planned, another plan holds the voice in the ending's bar or the bar before");
                    continue;
                }

                // ── Another voice holds a step of the phrase's plan: the ending voice answers it ──
                if (lead is { } leadStep)
                {
                    if (AnswerFor(s, leadStep, g) is not { } found)
                    {
                        noTone++;
                        ProbeTrace?.Invoke($"{where}: not planned, the voice's range does not hold the step that answers the phrase's close clear of the tones other plans fix");
                        continue;
                    }
                    Emit(g, new[]
                    {
                        Part(s, !leadStep.Rises, found.Arrival, found.Before, suspended: false,
                            ends: true, g, arrivalWholeBar: true,
                            beforeWholeBar: !leadStep.Suspended && Roll(seed, g, s, 4) < LineEndingCloseShares.NoteBeforeWholeBar),
                    }, found.Arrival);
                    done.Add((g, s));
                    planned++; answering++;
                    ProbeTrace?.Invoke($"{where}: PLANNED, it answers {freeSlots[leadStep.Slot].Name}'s step of the phrase's close: "
                        + $"{(leadStep.Rises ? "falls" : "rises")} onto {found.Arrival} from {found.Before}");
                    continue;
                }

                // ── No step is held there: two voices are planned ──
                var candidates = Partners(s, g, needsBarBefore: true);
                if (candidates.Count == 0)
                {
                    noPartner++;
                    ProbeTrace?.Invoke($"{where}: not planned, no second voice is free in the two bars");
                    continue;
                }
                bool endingRises = Roll(seed, g, s, 1) < LineEndingCloseShares.EndingVoiceRises[Place(s)];
                bool suspendedAsked = Roll(seed, g, s, 2) < options.SuspendedShare;
                // At a phrase's last bar that the phrase's own plan fixes tones in, the close
                // is the phrase's own: only the tone the phrase ends on.
                int onlyPc = IsPhraseLast(g) && cadencePinnedAt[g] ? Mod12(cf[g].Pitch) : -1;
                Tones? made = null;
                int partner = -1;
                bool partnerEndsToo = false;
                foreach (var (p, endsToo) in candidates)
                {
                    // The drawn roles and form first; then the plain form; then the roles
                    // exchanged, with the suspension and without.
                    foreach (var (rises, suspended) in new[]
                             {
                                 (endingRises, suspendedAsked), (endingRises, false), (!endingRises, suspendedAsked), (!endingRises, false),
                             })
                    {
                        int riser = rises ? s : p, faller = rises ? p : s;
                        if (suspended && !(g >= 2 && WholeBar(g - 2) && Abuts(g - 2) && phraseOf[g - 2] == phraseOf[g] && SingsFreely(riser, g - 2)))
                            continue;
                        made = TonesFor(riser, faller, g, suspended, onlyPc);
                        if (made is not null) break;
                    }
                    if (made is not null) { partner = p; partnerEndsToo = endsToo; break; }
                }
                if (made is null)
                {
                    noTone++;
                    ProbeTrace?.Invoke($"{where}: not planned, no arrival tone fits the voices' ranges and the tones other plans fix there");
                    continue;
                }
                bool partnerWholeBar = Roll(seed, g, s, 3) < LineEndingCloseShares.PartnerArrivalWholeBar;
                Emit(g, new[]
                {
                    Part(made.Rises, rises: true, made.RiserArrival, made.RiserArrival - made.Below, made.Suspended,
                        ends: made.Rises == s || partnerEndsToo, g, partnerWholeBar,
                        beforeWholeBar: Roll(seed, g, made.Rises, 4) < LineEndingCloseShares.NoteBeforeWholeBar),
                    Part(made.Falls, rises: false, made.FallerArrival, made.FallerArrival + made.Above, made.Suspended,
                        ends: made.Falls == s || partnerEndsToo, g, partnerWholeBar,
                        beforeWholeBar: Roll(seed, g, made.Falls, 4) < LineEndingCloseShares.NoteBeforeWholeBar),
                }, made.FallerArrival);
                // The held tone of the suspension sounds in the bar before as well.
                if (made.Suspended) Fix(made.Rises, g - 1, made.RiserArrival);
                done.Add((g, s));
                if (partnerEndsToo) { done.Add((g, partner)); together++; }
                planned++;
                if (made.Suspended) suspendedCount++;
                ProbeTrace?.Invoke($"{where}: PLANNED with {freeSlots[partner].Name}"
                    + (partnerEndsToo ? " (its line ends there too)" : "")
                    + $", {freeSlots[made.Rises].Name} rises {(made.Below == 1 ? "a semitone" : "a whole tone")} onto {made.RiserArrival}"
                    + $", {freeSlots[made.Falls].Name} falls {(made.Above == 1 ? "a semitone" : "a whole tone")} onto {made.FallerArrival}"
                    + (made.Suspended ? ", the rising voice suspended" : "")
                    + (onlyPc >= 0 ? ", at the phrase's last bar" : ""));
            }
            return new Result(closes, new Tally(endings.Count, notDrawn, planned, suspendedCount, together, answering, alreadyClosed,
                heldByPlan, noPartner, noTone));

            // The second voices free for a close with the ending voice at this bar, in a
            // drawn order by Palestrina's shares; a voice whose own line ends there first.
            List<(int Slot, bool EndsToo)> Partners(int s, int g, bool needsBarBefore)
            {
                var pool = new List<(int Slot, double Weight, bool EndsToo)>();
                for (int p = 0; p < voices; p++)
                {
                    if (p == s) continue;
                    bool endsToo = endings.Contains((g, p)) && !done.Contains((g, p));
                    bool free = (endsToo ? !held[p].Contains(g) : SingsFreely(p, g)) && (!needsBarBefore || SingsFreely(p, g - 1));
                    if (!free) continue;
                    double weight = LineEndingCloseShares.PartnerByPlace[Place(s)][Place(p)];
                    if (Place(p) == 1) weight /= innerVoices;
                    // [DESIGNER] Two lines that end in one bar are closed with each other
                    // before a third voice is brought in (his partner rests after the
                    // arrival too in 21% of his closes there).
                    if (endsToo) weight = Math.Max(weight, 1.0) * 3;
                    if (weight > 0) pool.Add((p, weight, endsToo));
                }
                var order = new List<(int Slot, bool EndsToo)>();
                for (int k = 0; pool.Count > 0; k++)
                {
                    double r = Roll(seed, g, s, 10 + k) * pool.Sum(c => c.Weight);
                    int pick = pool.Count - 1;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        r -= pool[i].Weight;
                        if (r < 0) { pick = i; break; }
                    }
                    order.Add((pool[pick].Slot, pool[pick].EndsToo));
                    pool.RemoveAt(pick);
                }
                return order;
            }

            // One voice's part of a close: its note before the step and its arrival.
            CadenceVoicePlan Part(int slot, bool rises, int arrival, int before, bool suspended, bool ends, int g,
                bool arrivalWholeBar, bool beforeWholeBar)
            {
                var shapes = new List<PlannedShape>();
                var pins = new List<PlannedPitch>();
                if (suspended && rises)
                {
                    // The arrival tone prepared on the weak minim two bars before and held
                    // over; resolved down a step on the weak minim of the bar before.
                    shapes.Add(new PlannedShape(g - 2, GivenNoteRhythm.TwoNotesTied));
                    shapes.Add(new PlannedShape(g - 1, GivenNoteRhythm.SuspensionAttack));
                    pins.Add(new PlannedPitch(g - 2, 1, arrival));
                    pins.Add(new PlannedPitch(g - 1, 0, before));
                }
                else if (suspended || beforeWholeBar)
                {
                    // One note through the bar before: under a suspension, the note the held
                    // tone is dissonant with.
                    shapes.Add(new PlannedShape(g - 1, GivenNoteRhythm.SingleNote));
                    pins.Add(new PlannedPitch(g - 1, 0, before));
                }
                else
                {
                    // A minim before the step; the bar's first minim is the search's.
                    shapes.Add(new PlannedShape(g - 1, GivenNoteRhythm.TwoNotes));
                    pins.Add(new PlannedPitch(g - 1, 1, before));
                }
                // The arrival: an ending voice's note is held through the bar (C175); a voice
                // that sings on holds it the bar or leaves it at the bar's middle. (Where the
                // ending voice rests from the bar's middle, the rest's own prescription
                // stands and none is added.)
                if (!(ends && halfRest[slot].Contains(g)))
                    shapes.Add(new PlannedShape(g, ends || arrivalWholeBar ? GivenNoteRhythm.SingleNote : GivenNoteRhythm.TwoNotes));
                pins.Add(new PlannedPitch(g, 0, arrival, ClosingTone: true));
                return new CadenceVoicePlan(slot, rises ? CadenceRole.Cantizans : CadenceRole.StepClose,
                    suspended && rises ? CadenceDevice.Suspension : CadenceDevice.None, shapes, pins);
            }

            void Emit(int g, IReadOnlyList<CadenceVoicePlan> parts, int closingTone)
            {
                closes.Add(new CadencePlanEntry(phraseOf[g], CadenceGrade.Weakened, closingTone, parts, LineEnding: true));
                foreach (var part in parts)
                {
                    foreach (var sh in part.Shapes) held[part.Slot].Add(sh.GivenIndex);
                    foreach (var pin in part.Pins) { held[part.Slot].Add(pin.GivenIndex); Fix(part.Slot, pin.GivenIndex, pin.Pitch); }
                }
            }

            // The step by which one voice answers a step the phrase's plan holds: onto the
            // same pitch name from the other side, the two standing at the arrival as his
            // do; null where the voice's range holds none clear of the other plans' tones.
            (int Arrival, int Before)? AnswerFor(int slot, HeldStep lead, int g)
            {
                bool falls = lead.Rises;
                int size = AnsweringStep(Mod12(lead.To), falls, Math.Abs(lead.To - lead.From), mode);
                if (size == 0) return null;
                var window = freeSlots[slot].Window;
                // (How far the RISING voice's arrival lies over the falling voice's.)
                var standings = new List<(int Apart, double Weight)>
                {
                    (12, LineEndingCloseShares.RiserAnOctaveAbove), (0, LineEndingCloseShares.Unison),
                    (-12, LineEndingCloseShares.RiserAnOctaveBelow), (24, LineEndingCloseShares.RiserTwoOctavesAbove),
                };
                int riser = falls ? lead.Slot : slot, faller = falls ? slot : lead.Slot;
                for (int j = 0; standings.Count > 0; j++)
                {
                    double q = Roll(seed, g, slot, 300 + j) * standings.Sum(x => x.Weight);
                    int take = standings.Count - 1;
                    for (int i = 0; i < standings.Count; i++)
                    {
                        q -= standings[i].Weight;
                        if (q < 0) { take = i; break; }
                    }
                    int apart = standings[take].Apart;
                    standings.RemoveAt(take);
                    if (apart > 0 && rank[riser] > rank[faller]) continue;
                    if (apart <= 0 && rank[riser] < rank[faller]) continue;
                    int arrival = falls ? lead.To - apart : lead.To + apart;
                    int before = falls ? arrival + size : arrival - size;
                    if (Math.Min(arrival, before) < window.Lowest || Math.Max(arrival, before) > window.Highest) continue;
                    if (ClashesAt(g, slot, lead.Slot, arrival) || ClashesAt(g - 1, slot, lead.Slot, before)) continue;
                    return (arrival, before);
                }
                return null;
            }

            // The tones of one close of two free voices, or null where none fits: an arrival
            // tone drawn at his degree shares among those the two ranges hold with their
            // steps, no planned tone clashing with a tone another plan fixes in the same bar.
            Tones? TonesFor(int riser, int faller, int g, bool suspended, int onlyPc)
            {
                var riserWindow = freeSlots[riser].Window;
                var fallerWindow = freeSlots[faller].Window;
                var names = new List<(int Pc, double Weight)>();
                for (int pc = 0; pc < 12; pc++)
                {
                    if (!mode.IsInMode(pc)) continue;
                    if (onlyPc >= 0 && pc != onlyPc) continue;
                    double weight = options.DegreeShares is { Count: 7 } shares ? shares[DegreeIndex(pc, mode.Finalis)] : 1.0;
                    if (weight > 0 && StepsOnto(pc, mode) is not null) names.Add((pc, weight));
                }
                for (int k = 0; names.Count > 0; k++)
                {
                    double r = Roll(seed, g, riser * 16 + faller, 100 + k) * names.Sum(x => x.Weight);
                    int pick = names.Count - 1;
                    for (int i = 0; i < names.Count; i++)
                    {
                        r -= names[i].Weight;
                        if (r < 0) { pick = i; break; }
                    }
                    int pc = names[pick].Pc;
                    names.RemoveAt(pick);
                    var (below, above) = StepsOnto(pc, mode)!.Value;

                    // How the two stand at the arrival, in a drawn order; the voice of the
                    // higher register is never the lower of the two.
                    var standings = new List<(int Apart, double Weight)>
                    {
                        (12, LineEndingCloseShares.RiserAnOctaveAbove), (0, LineEndingCloseShares.Unison),
                        (-12, LineEndingCloseShares.RiserAnOctaveBelow), (24, LineEndingCloseShares.RiserTwoOctavesAbove),
                    };
                    for (int j = 0; standings.Count > 0; j++)
                    {
                        double q = Roll(seed, g, riser * 16 + faller, 200 + k * 8 + j) * standings.Sum(x => x.Weight);
                        int take = standings.Count - 1;
                        for (int i = 0; i < standings.Count; i++)
                        {
                            q -= standings[i].Weight;
                            if (q < 0) { take = i; break; }
                        }
                        int apart = standings[take].Apart;
                        standings.RemoveAt(take);
                        if (apart > 0 && rank[riser] > rank[faller]) continue;
                        // In unison the rising voice comes from a third under the falling
                        // one: it is the voice of the lower register, as it is an octave below.
                        if (apart <= 0 && rank[riser] < rank[faller]) continue;

                        // The falling voice's arrival nearest its range's middle first.
                        double middle = (fallerWindow.Lowest + fallerWindow.Highest) / 2.0;
                        var arrivals = new List<int>();
                        for (int t = fallerWindow.Lowest; t <= fallerWindow.Highest; t++)
                            if (Mod12(t) == pc) arrivals.Add(t);
                        foreach (int fallerArrival in arrivals.OrderBy(t => Math.Abs(t - middle)).ThenBy(t => t))
                        {
                            int riserArrival = fallerArrival + apart;
                            int fallerBefore = fallerArrival + above, riserBefore = riserArrival - below;
                            if (fallerBefore > fallerWindow.Highest || fallerArrival < fallerWindow.Lowest) continue;
                            if (riserArrival > riserWindow.Highest || riserBefore < riserWindow.Lowest) continue;
                            // Against the tones other plans fix in the same bars.
                            if (ClashesAt(g, riser, faller, riserArrival) || ClashesAt(g, riser, faller, fallerArrival)) continue;
                            if (ClashesAt(g - 1, riser, faller, riserBefore) || ClashesAt(g - 1, riser, faller, fallerBefore)) continue;
                            // (The held tone may stand a fourth over a tone another plan fixes under it:
                            // a suspension too. Its preparation is consonant with every fixed tone.)
                            if (suspended && (ClashesAt(g - 1, riser, faller, riserArrival, fourthToo: false) || ClashesAt(g - 2, riser, faller, riserArrival))) continue;
                            return new Tones(riser, faller, riserArrival, fallerArrival, below, above, suspended);
                        }
                    }
                }
                return null;
            }

            bool ClashesAt(int given, int one, int other, int pitch, bool fourthToo = true)
            {
                if (given < 0 || given >= n || fixedTones[given] is not { } there) return false;
                foreach (var (slot, fixedTone) in there)
                    if (slot != one && slot != other && Clash(pitch, fixedTone)
                        && (fourthToo || Math.Abs(pitch - fixedTone) % 12 != 5 || pitch < fixedTone)) return true;
                return false;
            }
        }
    }
}
