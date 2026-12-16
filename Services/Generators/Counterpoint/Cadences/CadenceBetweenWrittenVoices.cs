using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C156 twelfth amendment (2026-11-28), AN EXPERIMENT ON ITS OWN SWITCH, his "yes,
    /// build it on its own switch and measure": the suspension cadence made by TWO WRITTEN
    /// VOICES at a close of the chant inside the piece, while the chant holds another tone of
    /// the cadence through its note before the last. The cadence the planner made until now
    /// has the chant as the voice that steps down onto the arrival tone, so it stands only
    /// where the chant steps down onto its last note of the phrase.
    /// <para>Measured before it was built (Design, etc\CADENCES_BETWEEN_TWO_WRITTEN_VOICES_DESIGN_2026-11-28.md):
    /// in Palestrina's four-voice movements a voice that is neither of the two cadencing
    /// voices holds one note through the semibreve before the arrival in 56.0%; that note is
    /// the fifth above the arrival tone in 64.3%, the fourth above it in 21.1%, the stepping
    /// voice's own tone in 13.2%; from just before the arrival to the arrival such a voice
    /// goes from the fifth to the arrival tone (20.9%), the fifth (12.9%), the sixth (11.6%)
    /// or the third (6.6%), from the fourth to the third (12.0%) or the fifth (9.5%), from the
    /// second to the third (11.7%). The program's chants hold 17 phrase ends inside a piece;
    /// at 3.98 of them a piece the chant does not step down onto its last note but its last
    /// three notes fit this cadence by pitch and timing.</para>
    /// <para>The three cases, by the tone the chant holds (examples for an arrival on D):</para>
    /// <list type="bullet">
    /// <item><see cref="ChantTone.Fifth"/> (A): the two written voices above the chant make
    /// the cadence (E to D; D held, C sharp, D); the written voice below the chant holds the
    /// fifth through the chant's held note and falls a fifth or rises a fourth to the
    /// arrival tone, or is silent through the chant's last two notes where its range does
    /// not hold that. Only where the stepping voice falls a whole tone (a semitone above the
    /// arrival tone stands a tritone from its fifth).</item>
    /// <item><see cref="ChantTone.Fourth"/> (G): the lowest written voice below the chant
    /// steps down onto the arrival tone (E to D) and a written voice above carries the
    /// leading note. Where the stepping voice falls a whole tone the leading note stands a
    /// tritone from the chant's tone (the eighth amendment's cadence, the chant on the other
    /// note), drawn at the style's leading-note-tritone share.</item>
    /// <item><see cref="ChantTone.SteppingTone"/> (E): a written voice above the chant sings
    /// the chant's tone an octave higher and steps down onto the arrival tone, the other
    /// written voice above carries the leading note, and the written voice below holds the
    /// fifth and goes to the arrival tone where its range holds it; or the lowest written
    /// voice sings the chant's tone an octave lower and steps down.</item>
    /// </list>
    /// <para>Two things follow from the order in which the search writes the voices (the
    /// top voice whole against the chant alone, then the bottom voice, then the inner
    /// voices), each found by measurement on the first build (ruling C156 twelfth
    /// amendment holds the figures): (1) the cadence is not planned where the chant's last
    /// note is the fifth of the arrival: the arrival tone would stand a fourth above the
    /// chant in the voice written first, with no voice yet under it, and the search
    /// refuses it; (2) the lowest voice from the fifth holds ONE note through the chant's
    /// held note (struck again on the weak minim it would leave a dissonance against the
    /// held arrival tone by repetition, which no device licenses). Two further forms were
    /// built, measured and taken out again, because pieces were lost to the search's time
    /// limit: the voice with the leading note bound (<see cref="CadenceVoicePlan.Binding"/>),
    /// and the search told the tone the plan gives a lower voice not yet written.</para>
    /// Pure functions of their inputs (ruling D78); the same pitch test is read by the
    /// chant's lengthening (<see cref="ChantCloseLengthening"/>) and by the planner.
    /// </summary>
    public static class CadenceBetweenWrittenVoices
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const long Minim = Semibreve / 2;

        /// <summary>The tone of the cadence the chant holds through its note before the last.</summary>
        public enum ChantTone
        {
            /// <summary>The fifth above the arrival tone.</summary>
            Fifth,
            /// <summary>The fourth above the arrival tone.</summary>
            Fourth,
            /// <summary>The stepping voice's own tone, the mode's second above the arrival tone.</summary>
            SteppingTone,
        }

        /// <summary>What the planner made at one close: the written voices' parts, the
        /// arrival tone (in the stepping voice's octave) and the case.</summary>
        public sealed record Made(IReadOnlyList<CadenceVoicePlan> Voices, int ArrivalTone, ChantTone Case);

        /// <summary>Test switch, null in production: told, for every close the planner
        /// reads, the case it planned ("PLANNED ...") or why it planned none.</summary>
        internal static Action<string>? ProbeTrace;

        private static int Mod12(int v) => ((v % 12) + 12) % 12;

        /// <summary>The mode's second above <paramref name="pitchClass"/>: 2 where a whole
        /// tone above it is in the mode, 1 where only the semitone is, 0 where neither.</summary>
        private static int StepAbove(int pitchClass, ModeContext mode)
            => mode.IsInMode(pitchClass + 2) ? 2 : mode.IsInMode(pitchClass + 1) ? 1 : 0;

        /// <summary>
        /// The arrival tones (as pitch classes) on which the chant's last three notes of a
        /// phrase fit this cadence, each with the tone the chant then holds and whether the
        /// stepping voice falls a whole tone. The arrival tone lies in the mode and has a
        /// perfect fifth above it there; held over
        /// above the chant's note before the two (<paramref name="before"/>) it is consonant
        /// with it (the preparation); and the chant's last two notes are one of the admitted
        /// pairs. A close where the chant itself steps down onto the arrival tone is the
        /// planner's older cadence and is not listed. Nor is a close where the chant's last
        /// note is the fifth of the arrival (Palestrina's other voices stay on the fifth in
        /// 12.9% and go from the fourth to the fifth in 9.5%): the arrival tone would stand
        /// a fourth above the chant in the voice the search writes first.
        /// </summary>
        public static IEnumerable<(int ArrivalPc, ChantTone Case, bool WholeTone)> Admitted(
            int before, int held, int last, ModeContext mode)
        {
            for (int d = 0; d < 12; d++)
            {
                if (!mode.IsInMode(d)) continue;
                // The arrival tone carries a perfect fifth in the mode (B in the modes of
                // the white keys does not: the arrival could hold no fifth).
                if (!mode.IsInMode(d + 7)) continue;
                int step = StepAbove(d, mode);
                if (step == 0) continue;
                if (Mod12(d - before) is not (0 or 3 or 4 or 7 or 8 or 9)) continue;
                int x = Mod12(held - d), y = Mod12(last - d);
                if (x == 7 && step == 2 && y is 3 or 4 or 8 or 9 or 0)
                    yield return (d, ChantTone.Fifth, true);
                else if (x == 5 && y is 3 or 4)
                    yield return (d, ChantTone.Fourth, step == 2);
                else if (x == step && y is 3 or 4)
                    yield return (d, ChantTone.SteppingTone, step == 2);
            }
        }

        /// <summary>The style's share for an arrival on <paramref name="arrivalPc"/>, read
        /// by its place above the mode's final; 1 where the style states no shares.</summary>
        public static double DegreeWeight(int arrivalPc, ModeContext mode, IReadOnlyList<(int Steps, double Share)>? shares)
        {
            if (shares is null || shares.Count == 0) return 1.0;
            int steps = Mod12(arrivalPc - mode.Finalis) switch
            {
                0 => 0, 1 or 2 => 1, 3 or 4 => 2, 5 or 6 => 3, 7 => 4, 8 or 9 => 5, _ => 6,
            };
            foreach (var (s, share) in shares) if (s == steps) return Math.Max(0, share);
            return 0;
        }

        /// <summary>
        /// Whether the close whose note before the last is the chant's note number
        /// <paramref name="heldIndex"/> takes this cadence at the style's
        /// <paramref name="share"/>. Drawn from the note's number and the three pitches
        /// only, so that the chant's lengthening and the planner, which read the chant
        /// before and after its notes are moved, draw the same.
        /// </summary>
        public static bool Drawn(int heldIndex, int before, int held, int last, double share)
        {
            if (share >= 1) return true;
            if (share <= 0) return false;
            unchecked
            {
                ulong z = 0xC156_0012UL + (ulong)(heldIndex + 1) * 0x9E3779B97F4A7C15UL
                    + (ulong)(before & 0xFF) * 0x1F123BB5UL + (ulong)(held & 0xFF) * 0x5F356495UL + (ulong)(last & 0xFF) * 0x2545F491UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) * (1.0 / (1UL << 53)) < share;
            }
        }

        /// <summary>Whether the chant's last three notes of a phrase, by pitch alone, take
        /// this cadence on some arrival tone the style gives a share (the chant's
        /// lengthening asks this before the voices' ranges are known).</summary>
        public static bool AdmitsByPitch(int heldIndex, int before, int held, int last, ModeContext mode, CadenceExperiments experiments)
            => experiments.SuspensionCadencesBetweenTwoWrittenVoices
               && Drawn(heldIndex, before, held, last, experiments.BetweenTwoWrittenVoicesShare)
               && Admitted(before, held, last, mode).Any(c => DegreeWeight(c.ArrivalPc, mode, experiments.DegreeShares) > 0);

        /// <summary>Palestrina's form of the suspension against the chant's three notes:
        /// the note before the last is one semibreve from the start of a semibreve, the note
        /// before it runs into it with no rest and is one or more whole minims, and the last
        /// note follows with no rest.</summary>
        public static bool TimingFits(VoiceEvent before, VoiceEvent held, VoiceEvent last)
            => held.LengthChronons == Semibreve
               && ChantCloseLengthening.PreparesForSuspension(before, held)
               && held.StartChronons + held.LengthChronons == last.StartChronons;

        /// <summary>One close as the three cases read it.</summary>
        private sealed record Close(
            int ArrivalPc, int Step, VoiceEvent W, VoiceEvent X, VoiceEvent Y, int Antepenult, int Penult, int Last,
            IReadOnlyList<FreeVoiceSlotSpec> FreeSlots, List<int> Above, List<int> Below,
            bool WholeNotePreparation, List<string> Why);

        /// <summary>
        /// The written voices' parts for this cadence at the close whose three chant notes
        /// are <paramref name="antepenult"/>, <paramref name="penult"/> and
        /// <paramref name="last"/>; null where the timing or the pitches do not fit, the
        /// close is not drawn at the style's share, or no voice can take a part.
        /// Where several arrival tones fit, one is drawn at the style's cadence-degree
        /// shares (one stream a phrase from <paramref name="seed"/>).
        /// </summary>
        public static Made? Plan(
            IReadOnlyList<VoiceEvent> cf, int antepenult, int penult, int last,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots, ModeContext mode,
            CadenceExperiments experiments, long seed, int phrase)
        {
            Made? No(string why) { ProbeTrace?.Invoke(why); return null; }
            if (antepenult < 0 || penult < 0 || last >= cf.Count) return No("fewer than three chant notes in the phrase");
            var w = cf[antepenult]; var x = cf[penult]; var y = cf[last];
            var admitted = Admitted(w.Pitch, x.Pitch, y.Pitch, mode)
                .Select(c => (c.ArrivalPc, c.Case, c.WholeTone, Weight: DegreeWeight(c.ArrivalPc, mode, experiments.DegreeShares)))
                .Where(c => c.Weight > 0).ToList();
            if (admitted.Count == 0) return No("the chant's notes fit no arrival tone");
            if (!TimingFits(w, x, y))
                return No(x.LengthChronons < Semibreve ? "timing: the chant's note before its last is shorter than a semibreve"
                    : x.LengthChronons > Semibreve ? "timing: the chant's note before its last is longer than a semibreve"
                    : x.StartChronons % Semibreve != 0 ? "timing: the chant's note before its last does not begin a bar"
                    : x.StartChronons + x.LengthChronons != y.StartChronons ? "timing: a rest stands before the chant's last note"
                    : "timing: the chant's note before the two is not one or more whole minims running into the next");
            if (!Drawn(penult, w.Pitch, x.Pitch, y.Pitch, experiments.BetweenTwoWrittenVoicesShare)) return No("not drawn");

            // Both draws are made first, so the stream's use never hangs on what fits.
            var stream = MixedStream(seed, 0xC156_12UL + (ulong)phrase);
            double degreeRoll = stream.NextDouble(), tritoneRoll = stream.NextDouble();

            // The florid voices above and below the chant, highest first. The search writes
            // the highest written voice first, against the chant alone.
            var byCenter = Enumerable.Range(0, freeSlots.Count)
                .Where(i => freeSlots[i].Species == SpeciesLevel.Florid)
                .OrderByDescending(i => (freeSlots[i].Window.Lowest + freeSlots[i].Window.Highest) / 2.0).ToList();
            var above = byCenter.Where(i => freeSlots[i].Above).ToList();
            var below = byCenter.Where(i => !freeSlots[i].Above).ToList();
            bool wholeNotePreparation = (w.LengthChronons / Minim) % 2 == 1;

            var workable = new List<(double Weight, Made Made)>();
            var why = new List<string>();
            foreach (var c in admitted)
            {
                if (c.Case == ChantTone.Fourth && c.WholeTone && tritoneRoll >= experiments.LeadingNoteTritoneShare)
                {
                    why.Add("the chant on the fourth: not drawn at the leading-note-tritone share");
                    continue;
                }
                var close = new Close(c.ArrivalPc, c.WholeTone ? 2 : 1, w, x, y, antepenult, penult, last,
                    freeSlots, above, below, wholeNotePreparation, why);
                var made = c.Case switch
                {
                    ChantTone.Fifth => PlanOverTheFifth(close),
                    ChantTone.Fourth => PlanOverTheFourth(close),
                    _ => PlanBesideTheSteppingTone(close),
                };
                if (made is not null) workable.Add((c.Weight, made));
            }
            if (workable.Count == 0)
                return No("no voice can take a part: " + string.Join("; ", why.Distinct()));
            double r = degreeRoll * workable.Sum(c => c.Weight);
            var chosen = workable[^1].Made;
            foreach (var (weight, made) in workable)
            {
                r -= weight;
                if (r < 0) { chosen = made; break; }
            }
            ProbeTrace?.Invoke(chosen.Case switch
            {
                ChantTone.Fifth => "PLANNED, the chant holds the fifth above the arrival tone",
                ChantTone.Fourth => "PLANNED, the chant holds the fourth above the arrival tone",
                _ => "PLANNED, the chant holds the stepping voice's own tone",
            } + (chosen.Voices.Any(v => v.Role == CadenceRole.Basizans && v.Pins.Count > 0) ? ", three voices planned"
                : chosen.Voices.Any(v => v.RestGiven is { Count: > 0 }) ? ", the voice below silent" : ", two voices planned"));
            return chosen;
        }

        // ── The three cases ─────────────────────────────────────────────────────

        /// <summary>The tones of pitch class <paramref name="pc"/> in a voice's range, the
        /// nearest to the range's middle first.</summary>
        private static List<int> Tones(FreeVoiceSlotSpec spec, int pc)
        {
            double middle = (spec.Window.Lowest + spec.Window.Highest) / 2.0;
            var tones = new List<int>();
            for (int p = spec.Window.Lowest; p <= spec.Window.Highest; p++)
                if (Mod12(p) == pc) tones.Add(p);
            return tones.OrderBy(p => Math.Abs(p - middle)).ThenBy(p => p).ToList();
        }

        private static bool Holds(FreeVoiceSlotSpec spec, int pitch) => pitch >= spec.Window.Lowest && pitch <= spec.Window.Highest;

        /// <summary>The voice with the leading note: the arrival tone prepared over the
        /// chant's note before the two and tied over, the leading note on the weak minim
        /// of the chant's held note, the arrival tone at the chant's last note.</summary>
        private static CadenceVoicePlan Leading(Close c, int slot, int arrival, int leading)
            => new(slot, CadenceRole.Cantizans, CadenceDevice.Suspension,
                new[]
                {
                    new PlannedShape(c.Antepenult, c.WholeNotePreparation ? GivenNoteRhythm.SingleNoteTied : GivenNoteRhythm.TwoNotesTied),
                    new PlannedShape(c.Penult, GivenNoteRhythm.SuspensionAttack),
                    new PlannedShape(c.Last, GivenNoteRhythm.SingleNote),
                },
                new[]
                {
                    new PlannedPitch(c.Antepenult, c.WholeNotePreparation ? 0 : 1, arrival),
                    new PlannedPitch(c.Penult, 0, leading),
                    new PlannedPitch(c.Last, 0, arrival, ClosingTone: true),
                });

        /// <summary>The stepping voice: one note through the chant's held note, then the
        /// arrival tone.</summary>
        private static CadenceVoicePlan Stepping(Close c, int slot, int from, int arrival)
            => new(slot, CadenceRole.StepClose, CadenceDevice.None,
                new[] { new PlannedShape(c.Penult, GivenNoteRhythm.SingleNote), new PlannedShape(c.Last, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(c.Penult, 0, from), new PlannedPitch(c.Last, 0, arrival, ClosingTone: true) });

        /// <summary>The lowest voice from the fifth: the fifth held through the chant's
        /// held note, then the arrival tone.</summary>
        private static CadenceVoicePlan FromTheFifth(Close c, int slot, int fifth, int arrival)
            => new(slot, CadenceRole.Basizans, CadenceDevice.None,
                new[] { new PlannedShape(c.Penult, GivenNoteRhythm.SingleNote), new PlannedShape(c.Last, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(c.Penult, 0, fifth), new PlannedPitch(c.Last, 0, arrival, ClosingTone: true) });

        /// <summary>A voice below the chant silent through the chant's last two notes.</summary>
        private static CadenceVoicePlan Silent(Close c, int slot)
            => new(slot, CadenceRole.Basizans, CadenceDevice.None,
                Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: new[] { c.Penult, c.Last });

        /// <summary>The lowest written voice below the chant from the fifth above the
        /// arrival tone (under the chant's held note) to the arrival tone (under the
        /// chant's last note), falling a fifth or else rising a fourth; null where its
        /// range holds neither.</summary>
        private static CadenceVoicePlan? LowestFromTheFifth(Close c, int notOn)
        {
            if (c.Below.Count == 0) return null;
            int slot = c.Below[^1];
            var spec = c.FreeSlots[slot];
            foreach (int rise in new[] { -7, 5 })
                foreach (int fifth in Tones(spec, Mod12(c.ArrivalPc + 7)))
                {
                    int arrival = fifth + rise;
                    if (fifth >= c.X.Pitch || arrival >= c.Y.Pitch || arrival == notOn || !Holds(spec, arrival)) continue;
                    return FromTheFifth(c, slot, fifth, arrival);
                }
            return null;
        }

        /// <summary>The two cadencing voices among the written voices above the chant:
        /// the stepping voice down a step to the arrival tone, the other with the leading
        /// note; each tone above the chant's note sounding with it. Null where no pair of
        /// voices can take them.</summary>
        private static (CadenceVoicePlan Leading, CadenceVoicePlan Stepping, int Arrival)? TwoAbove(Close c, bool octaveOfTheChant)
        {
            if (c.Above.Count < 2) { c.Why.Add("fewer than two written voices above the chant"); return null; }
            foreach (var (lead, stepper, leadIsHigher) in new[] { (c.Above[0], c.Above[1], true), (c.Above[1], c.Above[0], false) })
            {
                var leadSpec = c.FreeSlots[lead]; var stepSpec = c.FreeSlots[stepper];
                foreach (int arrival in Tones(stepSpec, c.ArrivalPc))
                {
                    int from = arrival + c.Step;
                    if (!Holds(stepSpec, from) || from <= c.X.Pitch || arrival <= c.Y.Pitch) continue;
                    // Where the chant holds the stepping voice's own tone, the written
                    // voice sings it in a higher octave.
                    if (octaveOfTheChant && Mod12(from - c.X.Pitch) != 0) continue;
                    foreach (int close in Tones(leadSpec, c.ArrivalPc))
                    {
                        int leading = close - (c.Step == 2 ? 1 : 2);
                        if (!Holds(leadSpec, leading)) continue;
                        if (close <= c.W.Pitch || leading <= c.X.Pitch || close <= c.Y.Pitch || close == arrival) continue;
                        // The higher voice stays the higher of the two through the cadence.
                        if (leadIsHigher ? leading <= from : close >= arrival) continue;
                        return (Leading(c, lead, close, leading), Stepping(c, stepper, from, arrival), arrival);
                    }
                }
            }
            c.Why.Add("the ranges of the two voices above the chant do not hold the cadence's tones");
            return null;
        }

        /// <summary>The chant holds the fifth above the arrival tone.</summary>
        private static Made? PlanOverTheFifth(Close c)
        {
            if (TwoAbove(c, octaveOfTheChant: false) is not { } two) return null;
            var voices = new List<CadenceVoicePlan> { two.Leading, two.Stepping };
            if (LowestFromTheFifth(c, notOn: two.Arrival) is { } lowest) voices.Add(lowest);
            else foreach (int slot in c.Below) voices.Add(Silent(c, slot));
            return new Made(voices, two.Arrival, ChantTone.Fifth);
        }

        /// <summary>The chant holds the fourth above the arrival tone: the lowest written
        /// voice below it is the stepping voice.</summary>
        private static Made? PlanOverTheFourth(Close c)
            => StepperBelow(c, octaveOfTheChant: false) is { } made ? new Made(made.Voices, made.Arrival, ChantTone.Fourth) : null;

        /// <summary>The lowest written voice below the chant as the stepping voice, a
        /// written voice above the chant with the leading note, the top voice where its
        /// range holds the tones, else the next. (A first correction gave the leading note
        /// to the second voice, as Palestrina does twice as often; the top voice, written
        /// first and then unplanned, clashed with the lowest voice's held note, and the
        /// search gave that note up.)</summary>
        private static (List<CadenceVoicePlan> Voices, int Arrival)? StepperBelow(Close c, bool octaveOfTheChant)
        {
            if (c.Below.Count == 0 || c.Above.Count == 0)
            {
                c.Why.Add("no written voice below the chant, or none above it");
                return null;
            }
            int stepper = c.Below[^1];
            var stepSpec = c.FreeSlots[stepper];
            foreach (int arrival in Tones(stepSpec, c.ArrivalPc))
            {
                int from = arrival + c.Step;
                if (!Holds(stepSpec, from) || from >= c.X.Pitch || arrival >= c.Y.Pitch) continue;
                if (octaveOfTheChant && Mod12(from - c.X.Pitch) != 0) continue;
                foreach (int lead in c.Above)
                {
                    var leadSpec = c.FreeSlots[lead];
                    foreach (int close in Tones(leadSpec, c.ArrivalPc))
                    {
                        int leading = close - (c.Step == 2 ? 1 : 2);
                        if (!Holds(leadSpec, leading)) continue;
                        if (close <= c.W.Pitch || leading <= c.X.Pitch || close <= c.Y.Pitch) continue;
                        return (new List<CadenceVoicePlan> { Leading(c, lead, close, leading), Stepping(c, stepper, from, arrival) }, arrival);
                    }
                }
            }
            c.Why.Add("the ranges of the lowest voice and a voice above the chant do not hold the cadence's tones");
            return null;
        }

        /// <summary>The chant holds the stepping voice's own tone: a written voice above
        /// sings it an octave higher and steps down, or the lowest written voice sings it
        /// an octave lower and steps down.</summary>
        private static Made? PlanBesideTheSteppingTone(Close c)
        {
            if (TwoAbove(c, octaveOfTheChant: true) is { } two)
            {
                var voices = new List<CadenceVoicePlan> { two.Leading, two.Stepping };
                // Under a stepping voice that falls a semitone the fifth above the arrival
                // tone stands a tritone from it, so the lowest voice is left to the search.
                if (c.Step == 2 && LowestFromTheFifth(c, notOn: two.Arrival) is { } lowest) voices.Add(lowest);
                return new Made(voices, two.Arrival, ChantTone.SteppingTone);
            }
            return StepperBelow(c, octaveOfTheChant: true) is { } made ? new Made(made.Voices, made.Arrival, ChantTone.SteppingTone) : null;
        }

        private static Random MixedStream(long seed, ulong salt)
        {
            unchecked
            {
                ulong z = (ulong)seed + salt * 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return new Random((int)(z & 0x7FFFFFFF));
            }
        }
    }
}
