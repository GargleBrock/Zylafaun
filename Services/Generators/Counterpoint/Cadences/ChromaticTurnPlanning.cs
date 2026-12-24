using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C204 first amendment (2026-12-24, his "Yes, start on 1a to 4a"): THE CHROMATIC TURN,
    /// Gesualdo's; 0 in every other style. Two major triads whose roots lie a major third apart
    /// and that have ONE note in common, one voice moving from the one to the other by a
    /// chromatic semitone, both a measure long: B major, then G major, the B kept, D sharp
    /// falling to D, F sharp rising to G (Moro, lasso, the second pair of its opening; Cina
    /// 2020, example 4; Burdick 1982, pp. 16 to 19). Measured in 108 of his five-voice
    /// madrigals: 3.1 in 100 successions of triads join two a third apart with one note in
    /// common (Lassus 0.1, Palestrina 0), half of them between two triads a minim or longer.
    /// <para>WHERE IT STANDS: at a full stop (ruling C182), the one place of a piece the
    /// program writes where every voice already holds one planned triad, for two measures.
    /// At the style's share of the full stops that admit it, those two measures are sung as
    /// two: the arrival's triad for one measure, then the major triad a major third below it
    /// for the other. The voice on the arrival's major third falls a chromatic semitone (it
    /// becomes the second triad's fifth), the voice on its fifth rises a semitone (the second
    /// triad's root), every voice on the arrival tone itself holds it (the second triad's
    /// third), but the lowest voice, which falls a major third to the second triad's root
    /// where its range reaches it. The silent measure follows as before.</para>
    /// <para>A FULL STOP ADMITS IT where the chant's note there is the arrival tone (the chant
    /// holds it through both measures, so it must be the note in common), the lowest planned
    /// tone is the arrival tone too, a voice is planned on the major third, one on the fifth, and none on
    /// another tone than the triad's three, every voice that sings there has a planned tone,
    /// and the second triad's root is E flat, B flat, F, C or G (so the arrival stands on G,
    /// D, A, E or B; a turn from C or F would need A flat or D flat, which he all but never
    /// writes).</para>
    /// <para>THE SIMPLIFICATION, named in the ruling: Gesualdo places such a turn anywhere a
    /// slow passage stands, and in either direction; here it stands only at a full stop,
    /// only falling, and only with the chant's note as the note in common.</para>
    /// <para>A pure function of the plans and the line (ruling D78).</para>
    /// </summary>
    public static class ChromaticTurnPlanner
    {
        /// <param name="FullStops">The full stops the plan's line holds.</param>
        /// <param name="Turned">Those given the turn.</param>
        /// <param name="NotDrawn">Those that admit it and were not drawn at the style's share.</param>
        /// <param name="ChantNotOnTheArrivalTone">The chant's note is not the arrival tone, or no cadence is planned.</param>
        /// <param name="NoMajorThird">No voice is planned on the major third, or one on a tone outside the triad.</param>
        /// <param name="AVoiceIsFree">A voice sings there with no planned tone.</param>
        /// <param name="SecondTriadTooFar">The second triad's root would be A flat, D flat or further.</param>
        /// <param name="LowestVoiceFalls">Turns in which the lowest voice falls to the second triad's root.</param>
        /// <param name="NoVoiceForTheSecondRoot">No voice is planned on the fifth, which rises to the second triad's root.</param>
        public sealed record Tally(int FullStops, int Turned, int NotDrawn, int ChantNotOnTheArrivalTone, int NoMajorThird,
            int AVoiceIsFree, int SecondTriadTooFar, int LowestVoiceFalls, int NoVoiceForTheSecondRoot = 0);

        /// <summary>The roots the second triad may stand on: E flat, B flat, F, C, G.</summary>
        private static readonly int[] SecondRoots = { 3, 10, 5, 0, 7 };

        /// <summary>The plans with the turns; the same list where none is planned.</summary>
        public static (IReadOnlyList<CadencePlanEntry> Plans, Tally Tally) Plan(
            IReadOnlyList<CadencePlanEntry>? plans,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            double share,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans = null,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans = null,
            long seed = 0)
        {
            var list = plans ?? Array.Empty<CadencePlanEntry>();
            var stops = ChantDivisions.FullStopPhrases(given, phrases);
            if (stops.Count == 0 || share <= 0) return (list, new Tally(stops.Count, 0, 0, 0, 0, 0, 0, 0));

            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var lastOf = new Dictionary<int, int>();
            for (int g = 0; g < given.Count; g++) lastOf[PhraseOf(given[g].StartChronons)] = g;
            static int Pc(int pitch) => ((pitch % 12) + 12) % 12;

            int turned = 0, notDrawn = 0, chantElsewhere = 0, noThird = 0, free = 0, tooFar = 0, lowestFalls = 0, noSecondRoot = 0;
            var result = list.ToList();
            foreach (int p in stops.OrderBy(x => x))
            {
                if (!lastOf.TryGetValue(p, out int last)) continue;
                var cadence = result.FirstOrDefault(e => !e.LineEnding && e.Phrase == p);
                if (cadence is null || Pc(given[last].Pitch) != Pc(cadence.ClosingTone)) { chantElsewhere++; continue; }
                int root = Pc(cadence.ClosingTone);

                // Every voice's planned tone in the closing note's place.
                var planned = new Dictionary<int, int>();
                var singsUnplanned = new HashSet<int>();
                foreach (var entry in result)
                    foreach (var vp in entry.Voices)
                    {
                        var here = vp.Pins.Where(pin => pin.GivenIndex == last).ToList();
                        if (here.Count == 1 && here[0].AttackOrdinal == 0) planned[vp.Slot] = here[0].Pitch;
                        else if (here.Count > 0 || vp.Shapes.Any(s => s.GivenIndex == last)) singsUnplanned.Add(vp.Slot);
                    }
                var resting = new HashSet<int>();
                foreach (var entry in result)
                    foreach (var vp in entry.Voices)
                        if (vp.RestGiven is { } silent && silent.Contains(last)) resting.Add(vp.Slot);
                if (imitationPlans is not null)
                    foreach (var point in imitationPlans)
                        foreach (var e in point.Entries)
                        {
                            if (e.EntryGivenIndex > last && e.RestFromGivenIndex(point.FirstGivenIndex) <= last) resting.Add(e.Slot);
                            if (e.Shapes.Any(s => s.GivenIndex == last) || e.Pins.Any(pin => pin.GivenIndex == last)) singsUnplanned.Add(e.Slot);
                        }
                if (seamPlans is not null)
                    foreach (var seam in seamPlans)
                        foreach (int slot in seam.RestingSlots)
                            if (seam.RestFromGivenIndex <= last && last < seam.RestEntryGivenIndex) resting.Add(slot);
                bool aVoiceIsFree = singsUnplanned.Any(slot => !planned.ContainsKey(slot));
                for (int slot = 0; slot < freeSlots.Count && !aVoiceIsFree; slot++)
                    if (!planned.ContainsKey(slot) && !resting.Contains(slot)) aVoiceIsFree = true;
                if (aVoiceIsFree) { free++; continue; }

                if (planned.Count == 0 || !planned.Values.Any(t => Pc(t - root) == 4)
                    || planned.Values.Any(t => Pc(t - root) is not (0 or 4 or 7))
                    || Pc(Math.Min(planned.Values.Min(), given[last].Pitch)) != root)
                { noThird++; continue; }
                if (!SecondRoots.Contains(Pc(root + 8))) { tooFar++; continue; }

                // The lowest voice falls to the second triad's root where it lies under the
                // chant's note and its range reaches the tone.
                int lowestSlot = planned.OrderBy(kv => kv.Value).First().Key;
                int lowestTone = planned[lowestSlot];
                bool lowestMayFall = LowestVoiceFallsToTheRoot && lowestTone < given[last].Pitch
                    && Pc(lowestTone - root) == 0 && lowestTone - 4 >= freeSlots[lowestSlot].Window.Lowest;
                // A voice must come to the second triad's root: the voice on the fifth, rising,
                // or the lowest voice, falling. With neither, the major third would fall alone
                // and the arrival's triad only turn minor (G major, G minor): no turn. (The
                // first set: 28 of 225 turns came out so.)
                // (The second set: where only the lowest voice could bring the root and the
                // search then refused its fall, the triad again only turned minor, 9 of 201;
                // so a voice on the fifth is required, and the lowest voice's fall is an addition.)
                if (!planned.Values.Any(t => Pc(t - root) == 7)) { noSecondRoot++; continue; }
                if (LineEndingClosePlanner.Roll(seed, last, 0, 0x204) >= share) { notDrawn++; continue; }

                for (int i = 0; i < result.Count; i++)
                {
                    var entry = result[i];
                    if (!entry.Voices.Any(vp => planned.ContainsKey(vp.Slot) && vp.Pins.Any(pin => pin.GivenIndex == last))) continue;
                    var voices = new List<CadenceVoicePlan>(entry.Voices.Count);
                    foreach (var vp in entry.Voices)
                    {
                        var here = vp.Pins.Where(pin => pin.GivenIndex == last).ToList();
                        if (here.Count != 1 || !planned.TryGetValue(vp.Slot, out int tone) || here[0].Pitch != tone) { voices.Add(vp); continue; }
                        int second = Pc(tone - root) switch
                        {
                            4 => tone - 1,                                              // the major third falls a chromatic semitone
                            7 => tone + 1,                                              // the fifth rises a semitone
                            _ => vp.Slot == lowestSlot && lowestMayFall ? tone - 4 : tone,  // the arrival tone holds, or the lowest voice falls
                        };
                        if (second == tone) { voices.Add(vp); continue; }
                        // Where the search refuses the second tone it sings the first again
                        // (Fallbacks): the full stop then stands as it would without the turn.
                        var pins = vp.Pins.Append(new PlannedPitch(last, 1, second, Fallbacks: new[] { tone }, ChromaticTurn: true))
                            .OrderBy(pin => pin.GivenIndex).ThenBy(pin => pin.AttackOrdinal < 0 ? int.MaxValue : pin.AttackOrdinal).ToList();
                        var shapes = vp.Shapes.Where(s => s.GivenIndex != last)
                            .Append(new PlannedShape(last, GivenNoteRhythm.TwoNotes)).ToList();
                        voices.Add(vp with { Shapes = shapes, Pins = pins });
                    }
                    result[i] = entry with { Voices = voices };
                }
                turned++;
                if (lowestMayFall) lowestFalls++;
            }
            return (result, new Tally(stops.Count, turned, notDrawn, chantElsewhere, noThird, free, tooFar, lowestFalls, noSecondRoot));
        }

        /// <summary>[DESIGNER] The lowest voice falls a major third to the second triad's root
        /// (B major, then G major with G lowest), as in the opening of Moro, lasso. Off: it
        /// holds the arrival tone and the second triad stands with its third lowest.</summary>
        public const bool LowestVoiceFallsToTheRoot = true;
    }
}
