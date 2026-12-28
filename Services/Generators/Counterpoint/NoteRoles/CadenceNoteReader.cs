using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>
    /// Ruling C50 fifth amendment (2026-12-15; his "There are notes that say 'pinned by
    /// cadence,' but they don't say if they are in the cadence or actually part of the final
    /// cadential event or part of the approach ... it should also say what kind of cadence it
    /// is"). Writes onto each finished note its place in the mode and against the lowest voice,
    /// and, for a note of a cadence, where in the cadence it stands and what cadence it is.
    /// <para>The plan says only WHERE a cadence stands and what its goal note is. Its kind, and
    /// what each voice does in it, are read from the notes as they were finally written: the
    /// search may have given any voice's plan up. Runs once, after the search, and changes no
    /// note.</para>
    /// </summary>
    public static class CadenceNoteReader
    {
        private sealed record Cadence(
            CadencePlanEntry Plan, long From, long Arrival, long Until, int Goal, HashSet<int>? Slots);

        /// <summary>A voice at an arrival: what it sounds there, whether it struck it there, and
        /// the note that led straight to it.</summary>
        internal readonly record struct AtArrival(int? Pitch, bool Struck, int? Before);

        /// <summary>The voices with every note's record completed; the same list where nothing
        /// was recorded on the notes.</summary>
        public static List<SolvedVoice> Complete(List<SolvedVoice> voices, JointVoiceSearchRequest request)
        {
            if (!request.CaptureAnnotations || request.FixedVoices.Count == 0) return voices;
            var sounding = request.FixedVoices.Where(f => f.Sounding).Select(f => f.Events).ToList();
            var cadences = CadencesOf(request);
            var places = PlacesOf(voices, sounding, cadences, request);
            int final = request.Mode.Finalis;

            var result = new List<SolvedVoice>(voices.Count);
            for (int v = 0; v < voices.Count; v++)
            {
                var events = voices[v].Events.ToList();
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].Annotation is not { } record) continue;
                    events[i] = events[i] with
                    {
                        Annotation = record with
                        {
                            Cadence = places.TryGetValue((v, i), out var place) ? place : null,
                            Phrase = PhraseAt(request, events[i].StartChronons),
                            AboveFinal = Mod12(events[i].Pitch - final),
                            AboveLowestVoice = AboveLowest(voices, sounding, v, events[i]),
                        },
                    };
                }
                result.Add(voices[v] with { Events = events });
            }
            return result;
        }

        /// <summary>The planned cadences in order of arrival, one for each arrival. A plan that
        /// fixes no closing note (it only rests a voice) is no cadence; where a phrase's cadence
        /// and a line's close arrive together, the phrase's stands.</summary>
        private static List<Cadence> CadencesOf(JointVoiceSearchRequest request)
        {
            var given = request.FixedVoices[0].Events;
            var found = new List<Cadence>();
            foreach (var plan in request.CadencePlans ?? Array.Empty<CadencePlanEntry>())
            {
                var closing = plan.Voices.SelectMany(v => v.Pins).Where(p => p.ClosingTone
                    && p.GivenIndex >= 0 && p.GivenIndex < given.Count).Select(p => p.GivenIndex).ToList();
                if (closing.Count == 0) continue;
                int at = closing.GroupBy(g => g).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
                long arrival = given[at].StartChronons;
                // The approach: from the first note or rhythm the plan fixes; at the least the
                // given note before the arrival.
                long from = at > 0 ? given[at - 1].StartChronons : arrival;
                foreach (var voice in plan.Voices)
                {
                    foreach (var pin in voice.Pins)
                        if (pin.GivenIndex >= 0 && pin.GivenIndex < at) from = Math.Min(from, given[pin.GivenIndex].StartChronons);
                    foreach (var shape in voice.Shapes)
                        if (shape.GivenIndex >= 0 && shape.GivenIndex < at) from = Math.Min(from, given[shape.GivenIndex].StartChronons);
                    foreach (var tone in voice.RequiredTones ?? Array.Empty<RequiredTone>())
                        from = Math.Min(from, tone.StartChronons);
                }
                found.Add(new Cadence(plan, from, arrival, arrival + given[at].LengthChronons,
                    Mod12(plan.ClosingTone),
                    plan.LineEnding ? plan.Voices.Where(v => v.Pins.Any(p => p.ClosingTone)).Select(v => v.Slot).ToHashSet() : null));
            }
            return found.OrderBy(c => c.Arrival).ThenBy(c => c.Plan.LineEnding)
                .GroupBy(c => c.Arrival).Select(g => g.First()).ToList();
        }

        private static Dictionary<(int Voice, int Event), NoteCadenceRecord> PlacesOf(
            List<SolvedVoice> voices, List<IReadOnlyList<VoiceEvent>> sounding, List<Cadence> cadences,
            JointVoiceSearchRequest request)
        {
            var places = new Dictionary<(int, int), NoteCadenceRecord>();
            int lastPhrase = request.Phrases.Count - 1;
            for (int n = 0; n < cadences.Count; n++)
            {
                var c = cadences[n];
                bool TakesPart(int v) => c.Slots is null || c.Slots.Contains(v);

                var at = Enumerable.Range(0, voices.Count).Select(v => ReadArrival(voices[v].Events, c.Arrival)).ToList();
                var all = at.Where((_, v) => TakesPart(v)).ToList();
                if (c.Slots is null) all.AddRange(sounding.Select(line => ReadArrival(line, c.Arrival)));

                bool rises = all.Any(a => MovesTo(a, c.Goal) is 1 or 2);
                var kind = KindOf(all, c.Goal);
                bool completed = rises && kind is NoteCadenceKind.LowestFromTheFifth or NoteCadenceKind.LowestFromTheFourth
                    or NoteCadenceKind.LowestStepsDownAWholeTone or NoteCadenceKind.LowestStepsDownASemitone;
                bool plannedEvaded = !c.Plan.LineEnding && request.SeamPlans is { } seams
                    && seams.Any(s => s.Boundary == c.Plan.Phrase && s.Evasion is not null);
                bool evaded = kind == NoteCadenceKind.LowestGoesElsewhere || (plannedEvaded && !completed);
                bool suspended = Enumerable.Range(0, voices.Count).Any(v => TakesPart(v)
                    && MovesTo(at[v], c.Goal) is 1 or 2
                    && voices[v].Events.Any(e => e.StartChronons >= c.From && e.StartChronons < c.Arrival
                        && Mod12(e.Pitch - c.Goal) == 0 && IsSuspension(e)));

                for (int v = 0; v < voices.Count; v++)
                {
                    if (!TakesPart(v)) continue;
                    var events = voices[v].Events;
                    bool singsThrough = c.Slots is null && request.VoicesSingingThroughClose is { } through
                        && c.Plan.Phrase >= 0 && c.Plan.Phrase < through.Count && through[c.Plan.Phrase].Contains(v);
                    // A voice silent at the arrival, or given a part of the cadence's formula, does
                    // not merely sing on.
                    singsThrough = singsThrough && at[v].Pitch is not null
                        && !events.Any(e => e.StartChronons < c.Until && e.StartChronons + e.LengthChronons > c.From
                            && e.Annotation?.Binding == NoteBindingKind.CadenceFormula);
                    int before = events.Count(e => e.StartChronons < c.Arrival);
                    for (int i = 0; i < events.Count; i++)
                    {
                        long start = events[i].StartChronons, end = start + events[i].LengthChronons;
                        if (end <= c.From || start >= c.Until) continue;
                        var place = start >= c.Arrival
                            ? start == c.Arrival ? NoteCadencePlace.Arrival : NoteCadencePlace.AfterArrival
                            : end > c.Arrival ? NoteCadencePlace.HeldOverArrival
                            : end == c.Arrival ? NoteCadencePlace.LastBeforeArrival
                            : NoteCadencePlace.Approach;
                        // A note of two cadences belongs to the one whose arrival it is nearer.
                        if (places.TryGetValue((v, i), out var standing) && Rank(standing.Place) >= Rank(place)) continue;
                        places[(v, i)] = new NoteCadenceRecord(
                            n + 1, place, kind, rises, suspended, c.Plan.Grade == CadenceGrade.Full, evaded,
                            !c.Plan.LineEnding && c.Plan.Phrase == lastPhrase, c.Plan.LineEnding,
                            c.Goal, Mod12(c.Goal - request.Mode.Finalis), PartOf(at[v], c.Goal),
                            at[v].Pitch is int sung ? Mod12(sung - c.Goal) : -1, singsThrough,
                            start < c.Arrival ? before - i : 0);
                    }
                }
            }
            return places;
        }

        private static int Rank(NoteCadencePlace place) => place switch
        {
            NoteCadencePlace.Arrival or NoteCadencePlace.HeldOverArrival => 3,
            NoteCadencePlace.LastBeforeArrival => 2,
            NoteCadencePlace.Approach => 1,
            _ => 0,
        };

        private static AtArrival ReadArrival(IReadOnlyList<VoiceEvent> line, long arrival)
        {
            for (int i = 0; i < line.Count; i++)
            {
                long start = line[i].StartChronons;
                if (start > arrival) break;
                if (start + line[i].LengthChronons <= arrival) continue;
                bool struck = start == arrival;
                int? before = struck && i > 0 && line[i - 1].StartChronons + line[i - 1].LengthChronons == arrival
                    ? line[i - 1].Pitch : null;
                return new AtArrival(line[i].Pitch, struck, before);
            }
            return new AtArrival(null, false, null);
        }

        /// <summary>The semitones by which a voice moves onto the goal note at the arrival, or
        /// null where it does not move onto it.</summary>
        internal static int? MovesTo(AtArrival a, int goal)
            => a is { Pitch: int p, Before: int b } && Mod12(p - goal) == 0 ? p - b : null;

        internal static NoteCadenceKind KindOf(IReadOnlyList<AtArrival> all, int goal)
        {
            // Where two voices share the lowest note, the lower of them is the one that came to it
            // from the lower note.
            var heard = all.Where(a => a.Pitch is not null).OrderBy(a => a.Pitch).ThenBy(a => a.Before ?? int.MaxValue).ToList();
            if (heard.Count == 0) return NoteCadenceKind.NotCompleted;
            var lowest = heard[0];
            if (Mod12(lowest.Pitch!.Value - goal) != 0)
                return all.Any(a => MovesTo(a, goal) is -2 or -1 or 1 or 2)
                    ? NoteCadenceKind.LowestGoesElsewhere : NoteCadenceKind.NotCompleted;
            return MovesTo(lowest, goal) switch
            {
                -7 or 5 => NoteCadenceKind.LowestFromTheFifth,
                -5 or 7 => NoteCadenceKind.LowestFromTheFourth,
                -2 => NoteCadenceKind.LowestStepsDownAWholeTone,
                -1 => NoteCadenceKind.LowestStepsDownASemitone,
                1 or 2 => NoteCadenceKind.LowestRisesByStep,
                _ => NoteCadenceKind.LowestByAnotherWay,
            };
        }

        private static NoteCadenceVoicePart PartOf(AtArrival a, int goal)
        {
            if (a.Pitch is not int pitch) return NoteCadenceVoicePart.Rests;
            if (!a.Struck) return NoteCadenceVoicePart.HoldsOver;
            if (Mod12(pitch - goal) != 0) return NoteCadenceVoicePart.StrikesAnotherNote;
            return MovesTo(a, goal) switch
            {
                1 or 2 => NoteCadenceVoicePart.RisesByStep,
                -1 or -2 => NoteCadenceVoicePart.FallsByStep,
                _ => NoteCadenceVoicePart.ReachesTheGoal,
            };
        }

        private static bool IsSuspension(VoiceEvent e)
            => CounterpointNoteRole.Read(e.Role)?.Dissonance is DissonanceRole.Suspension76
                or DissonanceRole.Suspension43 or DissonanceRole.Suspension23 or DissonanceRole.Suspension98;

        /// <summary>The phrase a moment lies in, from 1; a moment between two phrases belongs to
        /// the one before; 0 before the first.</summary>
        private static int PhraseAt(JointVoiceSearchRequest request, long at)
        {
            int phrase = 0;
            for (int p = 0; p < request.Phrases.Count; p++)
                if ((long)request.Phrases[p].Start <= at) phrase = p + 1;
            return phrase;
        }

        private static int AboveLowest(List<SolvedVoice> voices, List<IReadOnlyList<VoiceEvent>> sounding, int own, VoiceEvent note)
        {
            int? lowest = null;
            void Hear(IReadOnlyList<VoiceEvent> line)
            {
                foreach (var e in line)
                {
                    if (e.StartChronons > note.StartChronons) break;
                    if (e.StartChronons + e.LengthChronons > note.StartChronons && (lowest is null || e.Pitch < lowest)) lowest = e.Pitch;
                }
            }
            for (int v = 0; v < voices.Count; v++) if (v != own) Hear(voices[v].Events);
            foreach (var line in sounding) Hear(line);
            return lowest is not int low ? -3 : note.Pitch < low ? -1 : note.Pitch - low;
        }

        private static int Mod12(int n) => ((n % 12) + 12) % 12;
    }
}
