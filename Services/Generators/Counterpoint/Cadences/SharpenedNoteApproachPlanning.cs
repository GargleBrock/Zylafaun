using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C181 (2026-12-11), AN EXPERIMENT, 0 AS SHIPPED. His finding of 2026-12-10 in
    /// "Mixolydian seed 2, before", measure 18: "The F# arrives without any preparation or
    /// rationalization." Measured (Palestrina's 499 four-voice movements, 5,848 sharpened
    /// notes, against 688 of the program's): before a sharpened note the voice sings the note
    /// a semitone above at 74.9% / 74.7%, the whole tone below at 20.7% / 3.8%, leaps to it at
    /// 2.5% / 19.1%, rests at 0.6% / 2.3%. A cadence plan with a suspension already comes to
    /// the sharpened note from the note above (the held tone resolving down); a plan with no
    /// suspension fixes the sharpened note alone, and the note before it is the search's.
    /// <para>This pass reads every cadence plan handed to the search (the phrases' own, the
    /// closes planned at line endings, those of two written voices) and, at
    /// <see cref="Options.Share"/> of the rising voices whose note before the arrival is
    /// sharpened and comes with no suspension, plans the bar it stands in as two minims: the
    /// first minim the approach, the second the sharpened note. The approach is the note a
    /// semitone above (the tone the voice then rises to) or the whole tone below; at
    /// <see cref="Options.FromTheToneBelowShare"/> of them the whole tone below is tried
    /// first. Where the search cannot write the first, it writes the other there, and where
    /// it can write neither it leaves that minim to its own choice, the sharpened note and
    /// the arrival still planned (the moving approach of ruling C146's first amendment): the
    /// pass never costs a cadence its plan.</para>
    /// <para>The cadence's other voices whose tone is fixed as their last note of that bar
    /// (the lowest voice's tone before its arrival) have that bar planned as two minims too,
    /// the tone the second: held through the bar, it would stand a fourth or a ninth under
    /// the approach struck over it (measured on the first build: most refusals of an approach
    /// were of that dissonance).</para>
    /// <para>Where the bar already holds two minims (a close at a line ending), only the
    /// approach is added. Where no rhythm is planned for the bar, the bar must be a
    /// semibreve or longer, the voice florid, and no other plan may hold the bar for that
    /// voice; elsewhere the plan stands as it was.</para>
    /// <para>Ruling C181 first amendment (2026-12-11, night; an experiment, 0 as shipped). At
    /// <see cref="Options.FillsTheBarShare"/> of the bars this pass would plan as two minims,
    /// the sharpened note is planned as ONE note the whole bar long, struck at the bar's
    /// start, and the approach is the voice's last note of the bar before (the same two
    /// tones, moving the same way). The cadence's other voices whose tone is fixed as their
    /// last note of the sharpened note's bar sing that tone the whole bar too. It is done
    /// only where the bar before abuts this one and no plan holds it for the voice; elsewhere
    /// the bar is two minims as before. Measured (the figure a voice sings from a sharpened
    /// note, 5,317 of Palestrina's in duple time): a rising sharpened note with no suspension
    /// is a semibreve from the bar's start, come to by step, at 4.8 in 100 figures, and a
    /// minim at the bar's middle, come to by step with the note before struck in that bar,
    /// at 14.4; the program with ruling C181's values wrote the first at 0.</para>
    /// </summary>
    public static class SharpenedNoteApproachPlanner
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <param name="Share">The share of the rising voices with a sharpened note and no
        /// suspension whose bar is so planned (0 = none: the switch; 1 = wherever it can be
        /// done).</param>
        /// <param name="FromTheToneBelowShare">The share of those at which the whole tone
        /// below is tried first (the note above otherwise).</param>
        /// <param name="FillsTheBarShare">Ruling C181 first amendment: the share of the bars
        /// so planned in which the sharpened note is one note the whole bar long and the
        /// approach is the voice's last note of the bar before (0 = none).</param>
        public sealed record Options(double Share, double FromTheToneBelowShare, double FillsTheBarShare = 0);

        /// <summary>What the pass did, for the Inspector and the probes.</summary>
        /// <param name="OtherVoicesSplit">The cadence's other voices whose tone at the end of
        /// that bar was then planned as the bar's second minim.</param>
        /// <param name="FillingTheBar">Of <paramref name="Planned"/>: the sharpened note
        /// planned the whole bar long (C181 first amendment).</param>
        /// <param name="BarBeforeNotFree">Drawn to fill the bar, and planned as two minims
        /// because the bar before does not abut or a plan holds it for the voice.</param>
        /// <param name="OtherVoicesHeld">The cadence's other voices whose tone at the end of
        /// a filled bar was then planned the whole bar long.</param>
        public sealed record Tally(
            int SharpenedNotes, int WithASuspension, int NotDrawn, int Planned, int FromBelowFirst,
            int OneApproachOnly, int BarHeldByAnotherPlan, int BarTooShort, int NoApproachInRange, int OtherForm,
            int OtherVoicesSplit = 0, int FillingTheBar = 0, int BarBeforeNotFree = 0, int OtherVoicesHeld = 0);

        /// <summary>The plans with the approaches added; the same list where nothing is
        /// changed.</summary>
        public static (IReadOnlyList<CadencePlanEntry> Plans, Tally Tally) Plan(
            IReadOnlyList<CadencePlanEntry>? plans,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            Options options,
            long seed)
        {
            var empty = new Tally(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            if (plans is null || plans.Count == 0 || options.Share <= 0)
                return (plans ?? Array.Empty<CadencePlanEntry>(), empty);

            // Every bar a plan holds for a voice (a rhythm, a tone, a planned rest), by plan
            // part, so that a bar another part holds is left alone.
            var holders = new Dictionary<(int Slot, int Given), List<CadenceVoicePlan>>();
            foreach (var entry in plans)
                foreach (var vp in entry.Voices)
                {
                    void Hold(int g)
                    {
                        var key = (vp.Slot, g);
                        if (!holders.TryGetValue(key, out var list)) holders[key] = list = new List<CadenceVoicePlan>(1);
                        if (!list.Contains(vp)) list.Add(vp);
                    }
                    foreach (var s in vp.Shapes) Hold(s.GivenIndex);
                    foreach (var p in vp.Pins) Hold(p.GivenIndex);
                    if (vp.RestGiven is { } rests) foreach (int g in rests) Hold(g);
                }

            int sharpened = 0, suspended = 0, notDrawn = 0, planned = 0, belowFirst = 0, oneOnly = 0,
                heldByAnother = 0, tooShort = 0, noneInRange = 0, otherForm = 0;
            int othersSplit = 0, filling = 0, barBeforeNotFree = 0, othersHeld = 0;
            var result = new List<CadencePlanEntry>(plans.Count);
            bool changed = false;
            foreach (var entry in plans)
            {
                var voices = new List<CadenceVoicePlan>(entry.Voices.Count);
                bool entryChanged = false;
                var approachedBars = new List<(int Slot, int Given, bool Filled)>(1);
                foreach (var vp in entry.Voices)
                {
                    var rewritten = Rewrite(vp, out int approachedAt, out bool filled);
                    if (!ReferenceEquals(rewritten, vp)) entryChanged = true;
                    if (approachedAt >= 0) approachedBars.Add((vp.Slot, approachedAt, filled));
                    voices.Add(rewritten);
                }
                // The cadence's other voices whose tone is fixed as their last note of that
                // bar (the lowest voice's, before its arrival): that bar too is planned as two
                // minims, the tone the second, so that the first is free to stand under the
                // approach (a tone held through the bar, the approach's note above it would be
                // a fourth or a ninth struck against it).
                // C181 first amendment: under a sharpened note that fills its bar, that tone
                // is planned the whole bar long instead (the lowest voice's D a semibreve
                // under the F sharp).
                foreach (var (slot, g, filled) in approachedBars)
                    for (int i = 0; i < voices.Count; i++)
                    {
                        var other = voices[i];
                        if (other.Slot == slot || other.Slot < 0 || other.Slot >= freeSlots.Count) continue;
                        if (freeSlots[other.Slot].Species != SpeciesLevel.Florid) continue;
                        if (other.Shapes.Any(s => s.GivenIndex == g)) continue;
                        var atBar = other.Pins.Where(p => p.GivenIndex == g).ToList();
                        if (atBar.Count != 1 || atBar[0].AttackOrdinal != -1 || atBar[0].ClosingTone) continue;
                        if (holders.TryGetValue((other.Slot, g), out var held)
                            && held.Any(o => !ReferenceEquals(o, entry.Voices[i]))) continue;
                        var tone = atBar[0];
                        voices[i] = other with
                        {
                            Shapes = other.Shapes.Append(new PlannedShape(g,
                                filled ? GivenNoteRhythm.SingleNote : GivenNoteRhythm.TwoNotes)).ToList(),
                            Pins = other.Pins.Select(p => p.Equals(tone) ? p with { AttackOrdinal = filled ? 0 : 1 } : p).ToList(),
                        };
                        if (filled) othersHeld++; else othersSplit++;
                        entryChanged = true;
                    }
                if (entryChanged) { result.Add(entry with { Voices = voices }); changed = true; }
                else result.Add(entry);
            }
            var tally = new Tally(sharpened, suspended, notDrawn, planned, belowFirst, oneOnly,
                heldByAnother, tooShort, noneInRange, otherForm, othersSplit, filling, barBeforeNotFree, othersHeld);
            return (changed ? result : plans, tally);

            CadenceVoicePlan Rewrite(CadenceVoicePlan vp, out int approachedAt, out bool filled)
            {
                approachedAt = -1;
                filled = false;
                if (vp.Role != CadenceRole.Cantizans) return vp;
                // The rising voice's sharpened note: a tone the mode does not hold, a step
                // below a planned arrival in the next bar.
                int at = -1;
                for (int i = 0; i < vp.Pins.Count; i++)
                {
                    var pin = vp.Pins[i];
                    if (pin.ClosingTone || pin.Fallbacks is not null || mode.IsInMode(pin.Pitch)) continue;
                    if (!vp.Pins.Any(c => c.ClosingTone && c.GivenIndex == pin.GivenIndex + 1)) continue;
                    at = i;
                    break;
                }
                if (at < 0) return vp;
                sharpened++;
                if (vp.Device == CadenceDevice.Suspension) { suspended++; return vp; }
                var sharp = vp.Pins[at];
                int g = sharp.GivenIndex;
                if (vp.Slot < 0 || vp.Slot >= freeSlots.Count || g < 0 || g >= given.Count) { otherForm++; return vp; }
                var spec = freeSlots[vp.Slot];
                GivenNoteRhythm? shape = null;
                foreach (var s in vp.Shapes) if (s.GivenIndex == g) shape = s.Shape;
                bool twoMinimsAlready = shape == GivenNoteRhythm.TwoNotes && sharp.AttackOrdinal == 1;
                if (twoMinimsAlready)
                {
                    if (vp.Pins.Any(p => p.GivenIndex == g && p.AttackOrdinal == 0)) { otherForm++; return vp; }
                }
                else if (shape is null && sharp.AttackOrdinal == -1)
                {
                    if (spec.Species != SpeciesLevel.Florid) { otherForm++; return vp; }
                    if (given[g].LengthChronons < Semibreve) { tooShort++; return vp; }
                    if (holders.TryGetValue((vp.Slot, g), out var others) && others.Any(o => !ReferenceEquals(o, vp)))
                    { heldByAnother++; return vp; }
                    if (vp.Pins.Count(p => p.GivenIndex == g) > 1) { otherForm++; return vp; }
                }
                else { otherForm++; return vp; }

                if (LineEndingClosePlanner.Roll(seed, g, vp.Slot, 0x181A) >= options.Share) { notDrawn++; return vp; }

                // The approaches, in the order tried: the note a semitone above and the whole
                // tone below, each in the voice's range and in the mode.
                int above = sharp.Pitch + 1, below = sharp.Pitch - 2;
                // A sharpened note that is turned aside (an evaded cadence: the voice does not
                // rise the semitone after it) is come to from above first: his sharpened notes
                // that do not rise are reached from the note above three times in four (607
                // against 210), so that the voice passes down through it.
                bool turnedAside = !vp.Pins.Any(c => c.ClosingTone && c.GivenIndex == g + 1 && c.Pitch == above);
                bool fromBelow = !turnedAside
                    && LineEndingClosePlanner.Roll(seed, g, vp.Slot, 0x181B) < options.FromTheToneBelowShare;
                var tones = new List<int>(2);
                foreach (int tone in fromBelow ? new[] { below, above } : new[] { above, below })
                    if (tone >= spec.Window.Lowest && tone <= spec.Window.Highest && mode.IsInMode(tone))
                        tones.Add(tone);
                if (tones.Count == 0) { noneInRange++; return vp; }
                planned++;
                if (tones[0] == below) belowFirst++;
                if (tones.Count == 1) oneOnly++;

                // C181 first amendment: at the style's share the sharpened note fills its bar
                // and the approach is the voice's last note of the bar before, where that bar
                // abuts this one and no plan holds it for the voice.
                if (!twoMinimsAlready && options.FillsTheBarShare > 0
                    && LineEndingClosePlanner.Roll(seed, g, vp.Slot, 0x181C) < options.FillsTheBarShare)
                {
                    bool barBeforeFree = g > 0
                        && given[g - 1].StartChronons + given[g - 1].LengthChronons == given[g].StartChronons
                        && !holders.ContainsKey((vp.Slot, g - 1));
                    if (barBeforeFree) filled = true; else barBeforeNotFree++;
                }

                var shapes = vp.Shapes.ToList();
                if (!twoMinimsAlready) shapes.Add(new PlannedShape(g, filled ? GivenNoteRhythm.SingleNote : GivenNoteRhythm.TwoNotes));
                var pins = new List<PlannedPitch>(vp.Pins.Count + 1);
                for (int i = 0; i < vp.Pins.Count; i++)
                {
                    if (i == at && filled)
                    {
                        pins.Add(new PlannedPitch(g - 1, -1, tones[0], Fallbacks: tones.Skip(1).ToArray(), StepApproach: true));
                        pins.Add(sharp with { AttackOrdinal = 0 });
                    }
                    else if (i == at)
                    {
                        pins.Add(new PlannedPitch(g, 0, tones[0], Fallbacks: tones.Skip(1).ToArray(), StepApproach: true));
                        pins.Add(sharp with { AttackOrdinal = 1 });
                    }
                    else pins.Add(vp.Pins[i]);
                }
                if (filled) filling++;
                approachedAt = g;
                return vp with { Shapes = shapes, Pins = pins };
            }
        }
    }
}
