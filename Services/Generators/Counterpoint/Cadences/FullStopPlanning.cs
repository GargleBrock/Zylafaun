using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C182 (2026-12-12, his "yes, build it on a switch"), AN EXPERIMENT, 0 AS SHIPPED.
    /// His finding in the Missa Papae Marcelli: "Look at the Kyrie. It is divided into sections
    /// by verse ... the Gloria is broken between the Filius Patris and the Qui tollis. Are you
    /// detecting this sort of full cadence? If there's not a rest between these, there should
    /// be." Measured (Palestrina's 1,319 movements): every voice of a movement holds one
    /// sonority a breve or longer and all end together, inside the movement, 394 times (of 76
    /// whole Kyries 64 have exactly two); the sonority is a breve at 90 in 100, a full major
    /// triad at 75; after it one voice begins alone at 47 in 100 and every voice together at
    /// 37. The program: once in 94 pieces.
    /// <para>Where the technique plans full stops, the plan's line holds them
    /// (<c>ChantLedPlanBuilder.BuildBars</c>): a section's closing note two bars long, then one
    /// bar with no note of the plan. The cadence planner carries that section's cadence out
    /// as a full cadence, the seam planner lets no voice carry its tone across the silent bar
    /// and evades nothing, and the planner of the points lets the next section begin with
    /// its own entries. THIS PASS reads every plan handed to the search and makes the
    /// arrival one sonority: in the closing note's place (one given note, two bars long)
    /// every voice of the cadence sings its arrival tone as ONE note, and every other voice
    /// that sings there sings one note too: a tone of the triad on the arrival tone (the
    /// highest of them tries the major third first, then the fifth, then the arrival tone;
    /// the others the fifth, then the arrival tone; the first trial, with those voices'
    /// notes left to the search, set a D minor sonority under a cadence onto A), and the
    /// search's own choice where none of them can be sung. So all the voices strike the
    /// sonority together, hold it a breve, and end together; the silent bar follows of
    /// itself, since nothing is generated where the plan's line has no note.</para>
    /// <para>A pure function of the plans and the line (ruling D78). It changes rhythms at the
    /// closing note, takes away the cadence's tones there that are not the arrival's, and
    /// gives the other voices the sonority's tones to try.</para>
    /// </summary>
    public static class FullStopPlanner
    {
        /// <param name="FullStops">The full stops the plan's line holds.</param>
        /// <param name="CadenceVoices">Voices of those cadences whose arrival was made one
        /// note the closing note's whole length.</param>
        /// <param name="OtherVoices">Voices with no part in the cadence given one note there;
        /// <paramref name="OtherVoicesGivenATone"/> of them a tone of the arrival's triad to
        /// try first.</param>
        /// <param name="TonesTakenAway">The cadences' tones at the closing note that were not
        /// the arrival's (a second note planned in that bar), taken away.</param>
        /// <param name="VoicesResting">Voices that rest through the closing note by another
        /// plan and are left resting.</param>
        /// <param name="NoCadencePlan">Full stops whose section has no cadence plan (every
        /// voice is then given one note there).</param>
        /// <param name="OneVoiceBeginsAlone">Full stops after which the voices with no entry
        /// in the next section's point are held back a bar or two, so that its leader begins
        /// alone; <paramref name="VoicesHeldBackAfter"/> those voices.</param>
        public sealed record Tally(int FullStops, int CadenceVoices, int OtherVoices, int TonesTakenAway, int VoicesResting, int NoCadencePlan, int OtherVoicesGivenATone = 0,
            int OneVoiceBeginsAlone = 0, int VoicesHeldBackAfter = 0);

        /// <summary>The plans with the full stops' rhythms; the same list where the line
        /// holds none.</summary>
        public static (IReadOnlyList<CadencePlanEntry> Plans, Tally Tally) Plan(
            IReadOnlyList<CadencePlanEntry>? plans,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans = null,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans = null,
            long seed = 0)
        {
            var list = plans ?? Array.Empty<CadencePlanEntry>();
            var stops = ChantDivisions.FullStopPhrases(given, phrases);
            if (stops.Count == 0) return (list, new Tally(0, 0, 0, 0, 0, 0));

            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var lastOf = new Dictionary<int, int>();
            for (int g = 0; g < given.Count; g++) lastOf[PhraseOf(given[g].StartChronons)] = g;

            int cadenceVoices = 0, otherVoices = 0, tonesTakenAway = 0, voicesResting = 0, noCadencePlan = 0, tonesGiven = 0, oneAlone = 0, heldBack = 0;
            var result = list.ToList();
            foreach (int p in stops.OrderBy(x => x))
            {
                if (!lastOf.TryGetValue(p, out int last)) continue;
                var shaped = new HashSet<int>();
                bool hasCadence = false;
                for (int i = 0; i < result.Count; i++)
                {
                    var entry = result[i];
                    if (!entry.Voices.Any(vp => vp.Shapes.Any(s => s.GivenIndex == last) || vp.Pins.Any(pin => pin.GivenIndex == last)))
                        continue;
                    if (!entry.LineEnding && entry.Phrase == p) hasCadence = true;
                    var voices = new List<CadenceVoicePlan>(entry.Voices.Count);
                    foreach (var vp in entry.Voices)
                    {
                        bool touches = vp.Shapes.Any(s => s.GivenIndex == last) || vp.Pins.Any(pin => pin.GivenIndex == last);
                        if (!touches) { voices.Add(vp); continue; }
                        // The arrival's tone, the bar's one note; any other tone planned in
                        // that place goes.
                        var arrival = vp.Pins.Where(pin => pin.GivenIndex == last && pin.ClosingTone).Take(1).ToList();
                        int notArrival = vp.Pins.Count(pin => pin.GivenIndex == last) - arrival.Count;
                        tonesTakenAway += notArrival;
                        var pins = vp.Pins.Where(pin => pin.GivenIndex != last)
                            .Concat(arrival.Select(pin => pin with { AttackOrdinal = 0 }))
                            .OrderBy(pin => pin.GivenIndex).ThenBy(pin => pin.AttackOrdinal < 0 ? int.MaxValue : pin.AttackOrdinal).ToList();
                        var shapes = vp.Shapes.Where(s => s.GivenIndex != last)
                            .Append(new PlannedShape(last, GivenNoteRhythm.SingleNote)).ToList();
                        voices.Add(vp with { Shapes = shapes, Pins = pins });
                        if (shaped.Add(vp.Slot)) cadenceVoices++;
                    }
                    result[i] = entry with { Voices = voices };
                }
                if (!hasCadence) noCadencePlan++;

                // Where each voice rests through the closing note by another plan.
                var resting = new HashSet<int>();
                foreach (var entry in result)
                    foreach (var vp in entry.Voices)
                        if (vp.RestGiven is { } silent && silent.Contains(last)) resting.Add(vp.Slot);
                if (imitationPlans is not null)
                    foreach (var point in imitationPlans)
                        foreach (var e in point.Entries)
                        {
                            if (e.EntryGivenIndex > last && e.RestFromGivenIndex(point.FirstGivenIndex) <= last) resting.Add(e.Slot);
                            // A statement tone or rhythm of a point in that place stands as it is.
                            if (e.Shapes.Any(s => s.GivenIndex == last) || e.Pins.Any(pin => pin.GivenIndex == last)) shaped.Add(e.Slot);
                        }
                if (seamPlans is not null)
                    foreach (var seam in seamPlans)
                        foreach (int slot in seam.RestingSlots)
                            if (seam.RestFromGivenIndex <= last && last < seam.RestEntryGivenIndex) resting.Add(slot);

                // The arrival's sonority: the triad on the cadence's arrival tone, where the
                // lowest arrival the cadence plans is that tone (it is then the sonority's
                // lowest note).
                var cadence = result.FirstOrDefault(e => !e.LineEnding && e.Phrase == p);
                var arrivals = result.Where(e => e.Phrase == p).SelectMany(e => e.Voices)
                    .SelectMany(vp => vp.Pins.Where(pin => pin.GivenIndex == last && pin.ClosingTone).Select(pin => pin.Pitch)).ToList();
                int rootPc = cadence is null ? -1 : ((cadence.ClosingTone % 12) + 12) % 12;
                int lowestArrival = arrivals.Count > 0 ? arrivals.Min() : int.MinValue;
                bool sonorityKnown = rootPc >= 0 && arrivals.Count > 0 && ((lowestArrival % 12) + 12) % 12 == rootPc;

                // Every other voice that sings there: one note. Where the sonority is known,
                // a tone of it: the higher of them tries the major third first, then the
                // fifth, then the arrival tone; the others the fifth, then the arrival tone
                // (so that the sonority is a full major triad where the voices can reach
                // it, Palestrina's at 75 in 100 of his full stops, and never holds two major
                // thirds). A voice lying under the lowest arrival takes the arrival tone
                // only. Where none of its tones can be sung the search chooses the note.
                var others = new List<int>();
                for (int slot = 0; slot < freeSlots.Count; slot++)
                {
                    if (shaped.Contains(slot)) continue;
                    if (resting.Contains(slot)) { voicesResting++; continue; }
                    if (freeSlots[slot].Species != SpeciesLevel.Florid) continue;
                    others.Add(slot);
                }
                double Centre(int slot) => (freeSlots[slot].Window.Lowest + freeSlots[slot].Window.Highest) / 2.0;
                others = others.OrderByDescending(Centre).ToList();
                var added = new List<CadenceVoicePlan>();
                for (int i = 0; i < others.Count; i++)
                {
                    int slot = others[i];
                    var pins = Array.Empty<PlannedPitch>();
                    if (sonorityKnown)
                    {
                        var window = freeSlots[slot].Window;
                        List<int> TonesOf(int above) => Enumerable.Range(window.Lowest, Math.Max(0, window.Highest - window.Lowest + 1))
                            .Where(pitch => ((pitch % 12) + 12) % 12 == (rootPc + above) % 12
                                && (above == 0 || pitch > lowestArrival))
                            .OrderBy(pitch => Math.Abs(pitch - Centre(slot))).ToList();
                        var tones = new List<int>();
                        if (i == 0) tones.AddRange(TonesOf(4));
                        tones.AddRange(TonesOf(7));
                        tones.AddRange(TonesOf(0));
                        if (tones.Count > 0)
                        {
                            pins = new[] { new PlannedPitch(last, 0, tones[0], ClosingTone: true, Fallbacks: tones.Skip(1).ToArray()) };
                            tonesGiven++;
                        }
                    }
                    added.Add(new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                        new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }, pins,
                        // The search goes back over the notes before the tone before it gives it up.
                        Binding: pins.Length > 0 && !ProbeTonesNotBinding));
                    otherVoices++;
                }
                if (added.Count > 0)
                {
                    // The other voices are the cadence's completing voices: parts of its own
                    // plan (a completing voice may leap to its closing tone, ruling C20.4). A
                    // plan of its own at a line ending is given up too readily: the first
                    // build handed them over so, and the search kept none of their tones.
                    int at = cadence is null ? -1 : result.FindIndex(e => ReferenceEquals(e, cadence));
                    if (at >= 0) result[at] = cadence! with { Voices = cadence.Voices.Concat(added).ToList() };
                    else result.Add(new CadencePlanEntry(p, CadenceGrade.Weakened, given[last].Pitch, added, LineEnding: true));
                }

                // After the silent bar: ONE VOICE BEGINS ALONE at about half of the full
                // stops (Palestrina: one voice alone at 47 in 100 of his, every voice
                // together at 37, several at 15; the first build had two or three voices
                // begin together at 94 in 100, because only the voices that state the
                // soggetto waited for their entries). Where the next section's point is led
                // from its first bar, each voice with no entry in it rests that bar, the
                // second of them two bars, never into the section's last three bars (its
                // cadence's). The draw is of the seed and the place.
                int first = last + 1;
                var next = imitationPlans?.FirstOrDefault(pt => pt.Phrase == p + 1);
                if (next is not null && first < given.Count && lastOf.TryGetValue(p + 1, out int lastOfNext)
                    && next.Entries.Any(e => e.EntryGivenIndex == first)
                    && LineEndingClosePlanner.Roll(seed, last, 0, 0x18C) < OneVoiceBeginsAloneShare)
                {
                    int room = lastOfNext - 2 - first;   // bars before the cadence's three
                    var entering = next.Entries.Select(e => e.Slot).ToHashSet();
                    int waiting = 0;
                    for (int slot = 0; slot < freeSlots.Count && room >= 2; slot++)
                    {
                        if (entering.Contains(slot) || freeSlots[slot].Species != SpeciesLevel.Florid) continue;
                        int bars = Math.Min(1 + waiting, room - 1);
                        var silent = Enumerable.Range(first, bars).ToList();
                        // A voice another plan holds or rests in those bars is left as it is.
                        if (result.Any(e => e.Voices.Any(vp => vp.Slot == slot
                                && (vp.Shapes.Any(s => silent.Contains(s.GivenIndex)) || vp.Pins.Any(pin => silent.Contains(pin.GivenIndex))
                                    || (vp.RestGiven?.Any(silent.Contains) ?? false)))))
                            continue;
                        result.Add(new CadencePlanEntry(p + 1, CadenceGrade.Weakened, given[lastOfNext].Pitch,
                            new[]
                            {
                                new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                                    Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: silent),
                            },
                            LineEnding: true));
                        waiting++;
                        heldBack++;
                    }
                    if (waiting > 0) oneAlone++;
                }
            }
            return (result, new Tally(stops.Count, cadenceVoices, otherVoices, tonesTakenAway, voicesResting, noCadencePlan, tonesGiven, oneAlone, heldBack));
        }

        /// <summary>[DESIGNER] The share of the full stops after which one voice begins
        /// alone (Palestrina's 47 in 100).</summary>
        public const double OneVoiceBeginsAloneShare = 0.5;

        /// <summary>Test switch, per thread; false in the app: the other voices' tones are
        /// given up at the ordinary count of refusals (as the first trial had them), not
        /// held as binding.</summary>
        [ThreadStatic] internal static bool ProbeTonesNotBinding;
    }
}
