using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Views
{
    /// <summary>
    /// The words of the three parts a cadence box tells after the cadence's name (ruling C50 ninth
    /// amendment): the two beats before the cadence's chord, the chord, and the beat after it. Of the
    /// beats before, a voice is named where it does something for the cadence, rests, is dissonant or
    /// leaves the mode; at the chord every voice is; after it, those that strike a note or fall silent.
    /// </summary>
    internal static class CadencePassageWords
    {
        /// <summary>The lines, a part's heading marked. Glossary words are written as links.</summary>
        public static IReadOnlyList<(bool Heading, string Text)> Lines(Composition? composition, CompositionCadence cadence)
        {
            var lines = new List<(bool, string)>();
            if (CadencePassage.Read(composition, cadence) is not { } passage) return lines;
            string goal = EventPropertiesDialog.CadenceGoalName(cadence.Cadence);
            int goalTone = cadence.Cadence.GoalPitchClass;

            if (passage.Before.Count > 0)
            {
                lines.Add((true, $"{(passage.Before.Count == 1 ? "The beat before" : "The two beats before")}: {ChordsOf(passage.Before)} ({PlacesOf(passage.Before)})"));
                foreach (var voice in passage.Voices)
                    if (BeforeTheChord(voice, passage, cadence, goal, goalTone) is { } told) lines.Add((false, $"{voice.Name}: {told}"));
            }

            string held = passage.BeatsHeld == 1 ? "" : $", held {passage.BeatsHeld} beats";
            lines.Add((true, $"The cadence chord: {NameOf(passage.Arrival.Chord)}{(passage.Arrival.Chord?.LacksItsFifth == true ? ", no fifth" : "")} ({PlacesOf(new[] { passage.Arrival })}{held})"));
            if (WhyNotAFullCadence(passage, cadence.Cadence, goal, goalTone) is { } why) lines.Add((false, why));
            if (CadenceMadeInstead(passage, cadence.Cadence, goalTone) is { } instead) lines.Add((false, instead));
            foreach (var voice in passage.Voices)
                lines.Add((false, $"{voice.Name}: {AtTheChord(voice, passage.Arrival, goalTone)}"));

            if (passage.After is not { } after) lines.Add((true, "The beat after: the piece has ended"));
            else
            {
                lines.Add((true, $"The beat after: {NameOf(after.Chord)} ({PlacesOf(new[] { after })})"));
                if (after.Chord is not null)
                    foreach (var voice in passage.Voices)
                        if (AfterTheChord(voice, after.At) is { } told) lines.Add((false, $"{voice.Name}: {told}"));
            }
            return lines;
        }

        private static string NameOf(PassageChord? chord)
            => chord is null ? "every voice rests" : chord.Name + (chord.Lowest is { } lowest ? $", {lowest} lowest" : "");

        private static string ChordsOf(IReadOnlyList<PassageBeat> beats)
        {
            var names = beats.Select(b => NameOf(b.Chord)).ToList();
            return names.Distinct().Count() == 1 ? names[0] : string.Join(", then ", names);
        }

        private static string PlacesOf(IReadOnlyList<PassageBeat> beats)
            => string.Join("; ", beats.GroupBy(b => b.Measure).Select(g => $"measure {g.Key}, beat{(g.Count() == 1 ? "" : "s")} {string.Join(" and ", g.Select(b => b.Beat))}"));

        private static string? BeforeTheChord(PassageVoice voice, CadencePassage passage, CompositionCadence cadence, string goal, int goalTone)
        {
            ulong from = passage.Before[0].At, arrival = passage.Arrival.At;
            var notes = voice.Notes.Where(n => n.End > from && n.Start < arrival).ToList();
            if (notes.Count == 0) return "rests";
            var told = new List<string>();
            PassageNote? fallenTo = null;
            foreach (var note in notes)
            {
                var next = voice.After(note);
                var signs = new List<string>();
                if (note.End == arrival && next is not null && next.Pitch % 12 == goalTone && next.Pitch - note.Pitch is 1 or 2)
                    signs.Add($"the {(next.Pitch - note.Pitch == 1 ? "half" : "whole")} step below the goal note {goal}");
                signs.AddRange(SignsOf(note, passage));
                if (note == fallenTo)
                {
                    if (signs.Count > 0) told[^1] += ", " + string.Join(", ", signs);
                    continue;
                }
                if (note.IsSuspended && next is not null && next.Start < arrival)
                {
                    string figure = cadence.Suspension?.Figure is { } f && note.Pitch % 12 == goalTone ? f + " " : "";
                    told.Add($"{note.Name}, held over, is a {figure}[suspension](glossary:suspension) and falls to {next.Name}");
                    fallenTo = next;
                    continue;
                }
                if (signs.Count > 0) told.Add($"{note.Name}, {string.Join(", ", signs)}");
            }
            return told.Count == 0 ? null : string.Join("; ", told.Distinct());
        }

        /// <summary>Whether a note leaves the mode, and the dissonance it is. A dissonance shorter than a
        /// beat is not told.</summary>
        private static IEnumerable<string> SignsOf(PassageNote note, CadencePassage passage)
        {
            if (note.OutsideTheMode) yield return "outside the mode";
            ulong beat = passage.Before.Count > 0 ? passage.Arrival.At - passage.Before[^1].At : ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            if (note.End - note.Start < beat) yield break;
            string? dissonance = note.Dissonance switch
            {
                DissonanceRole.PassingTone => "a [passing tone](glossary:passing-tone)",
                DissonanceRole.NeighborTone => "a [neighbor tone](glossary:neighbor-tone-passing-tone-anticipation)",
                DissonanceRole.Cambiata => "a [cambiata](glossary:cambiata-nota-cambiata)",
                DissonanceRole.EscapeTone => "an [escape tone](glossary:escape-tone)",
                DissonanceRole.Anticipation => "an [anticipation](glossary:neighbor-tone-passing-tone-anticipation)",
                DissonanceRole.CadentialTritone => "in the cadence's tritone",
                DissonanceRole.Unlicensed => "a dissonance no rule allows",
                _ => null,
            };
            if (dissonance is not null) yield return dissonance;
        }

        /// <summary>What an evaded cadence or one that was not completed lacks.</summary>
        private static string? WhyNotAFullCadence(CadencePassage passage, NoteCadenceRecord cadence, string goal, int goalTone)
        {
            bool notCompleted = cadence.Kind == NoteCadenceKind.NotCompleted;
            if (!cadence.Evaded && !notCompleted) return null;
            var lowest = passage.Voices.Select(v => (v.Name, Note: v.At(passage.Arrival.At))).Where(x => x.Note is not null).Reverse().OrderBy(x => x.Note!.Pitch).FirstOrDefault();
            string what = notCompleted ? "Not completed" : "Evaded";
            if (lowest.Note is null) return null;
            if (lowest.Note.Pitch % 12 != goalTone) return $"{what}: the lowest voice, the {lowest.Name}, has {lowest.Note.Name}, not {goal}";
            return cadence.AVoiceRisesByStep ? $"{what}: the lowest voice, the {lowest.Name}, does not come to {goal} from its fifth, its fourth or by step"
                : $"{what}: no voice rises by step to {goal}";
        }

        /// <summary>C50 tenth amendment: an evaded cadence, or one not completed, whose chord is that of another
        /// cadence: the lowest voice falls a fifth (or rises a fourth) from the triad on the fifth above, or steps
        /// down while a voice rises by step to the same tone.</summary>
        private static string? CadenceMadeInstead(CadencePassage passage, NoteCadenceRecord cadence, int goalTone)
        {
            if (!cadence.Evaded && cadence.Kind != NoteCadenceKind.NotCompleted || passage.Before.Count == 0) return null;
            var moves = passage.Voices.Select(v => (v, Note: v.At(passage.Arrival.At))).Where(x => x.Note is not null)
                .Select(x => (Note: x.Note!, From: x.Note!.Start == passage.Arrival.At ? x.v.Before(x.Note) : null)).ToList();
            if (passage.Arrival.Chord is not { Lowest: null, Major: not null } chord || chord.Root == goalTone) return null;
            var lowest = moves.MinBy(m => m.Note.Pitch);
            if (lowest.From is null) return null;
            bool rises = moves.Any(m => m.From is not null && m.Note.Pitch % 12 == chord.Root && m.Note.Pitch - m.From.Pitch is 1 or 2);
            string? made = (lowest.Note.Pitch - lowest.From.Pitch) switch
            {
                -7 or 5 when passage.Before[^1].Chord is { Lowest: null, Major: true } from && from.Root == (chord.Root + 7) % 12 => "an [authentic cadence](glossary:authentic-cadence)",
                -2 when rises => "a stepwise cadence ([clausula vera](glossary:clausula-clausula-vera))",
                -1 when rises => "a [Phrygian cadence](glossary:phrygian-phrygian-dominant-phrygian-close)",
                _ => null,
            };
            return made is null ? null : $"It makes {made} on {lowest.Note.Name} instead{(rises ? "" : $"; no voice rises by step to {lowest.Note.Name}")}";
        }

        private static string AtTheChord(PassageVoice voice, PassageBeat arrival, int goalTone)
        {
            if (voice.At(arrival.At) is not { } note) return "rests";
            string place = PlaceIn(note, arrival.Chord, goalTone);
            if (note.Start < arrival.At) return $"holds {note.Name}{place}{(note.IsSuspended ? ", a [suspension](glossary:suspension)" : "")}";
            return MoveTo(voice.Before(note), note) + place + (note.OutsideTheMode ? ", outside the mode" : "") + (note.BeginsASoggetto ? ", and begins a [soggetto](glossary:soggetto)" : "");
        }

        private static string PlaceIn(PassageNote note, PassageChord? chord, int goalTone)
        {
            string? tone = chord is { Root: >= 0 } ? (((note.Pitch - chord.Root) % 12 + 12) % 12) switch { 0 => "the root", 3 or 4 => "the third", 6 or 7 => "the fifth", _ => null } : null;
            if (note.Pitch % 12 != goalTone) return tone is null ? "" : ", " + tone;
            return ", the goal note" + (tone is null or "the root" ? "" : $", here {tone}");
        }

        private static string? AfterTheChord(PassageVoice voice, ulong at)
        {
            if (voice.At(at) is not { } note) return voice.Notes.Any(n => n.End == at) ? "rests" : null;
            if (note.Start != at) return null;
            return MoveTo(voice.Before(note), note) + (note.OutsideTheMode ? ", outside the mode" : "") + (note.BeginsASoggetto ? ", and begins a [soggetto](glossary:soggetto)" : "");
        }

        private static readonly string[] Intervals = { "", "", "third", "fourth", "fifth", "sixth", "seventh", "octave" };

        private static string MoveTo(PassageNote? from, PassageNote to)
        {
            if (from is null) return $"enters on {to.Name}";
            int semitones = to.Pitch - from.Pitch, letters = Math.Abs(to.Step - from.Step);
            if (semitones == 0) return $"repeats {to.Name}";
            string size = letters <= 1 ? Math.Abs(semitones) switch { 1 => "a half step", 2 => "a whole step", _ => "a step" }
                : letters < Intervals.Length ? (letters == 7 ? "an " : "a ") + Intervals[letters] : "more than an octave";
            return $"{(semitones > 0 ? "rises" : "falls")} {size}, {from.Name} to {to.Name}";
        }
    }
}
