using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Views
{
    /// <summary>
    /// The words of the three parts a cadence box tells after the cadence's name (ruling C50 ninth
    /// amendment): the two beats before the cadence's chord, the chord, and the beat after it. Each
    /// part names what sounds and then only what bears on the cadence's quality (twelfth amendment,
    /// his words: "We really don't need to list what the notes are doing in the piano roll right
    /// before us. What we need are any summaries of information relevant to the qualities of the
    /// cadence"). The values themselves are <see cref="CadenceQualities"/>, which a caller with no
    /// window reads (thirteenth amendment); this class only puts them into words.
    /// </summary>
    internal static class CadencePassageWords
    {
        /// <summary>The lines, a part's heading marked. Glossary words are written as links.</summary>
        public static IReadOnlyList<(bool Heading, string Text)> Lines(Composition? composition, CompositionCadence cadence)
        {
            var lines = new List<(bool, string)>();
            if (CadenceQualities.Read(composition, cadence) is not { } q) return lines;
            var passage = q.Passage;
            string goal = EventPropertiesDialog.CadenceGoalName(cadence.Cadence);
            int goalTone = ((cadence.Cadence.GoalPitchClass % 12) + 12) % 12;
            void Tell(string? text) { if (text is not null) lines.Add((false, text)); }

            if (passage.Before.Count > 0)
            {
                lines.Add((true, $"{(passage.Before.Count == 1 ? "The beat before" : "The two beats before")}: {ChordsOf(passage.Before)} ({PlacesOf(passage.Before)})"));
                Tell(ChordBefore(q, goal));
                // Said once: the lines above the parts, or the chord's own lines, may say that no voice rises by step.
                bool saidElsewhere = q.Lacks == CadenceLack.NoVoiceRisesByStep
                    || EventPropertiesDialog.CadenceLines(cadence).Any(l => l.StartsWith("No voice rises", StringComparison.Ordinal));
                // A plagal cadence and a half cadence need no step below.
                bool needsNone = cadence.Cadence is { Kind: NoteCadenceKind.LowestFromTheFourth or NoteCadenceKind.HalfCadence, Evaded: false };
                Tell(Steps(q, goal, fromBelow: true) ?? (saidElsewhere || needsNone ? null : $"No voice has the step below the goal note {goal}"));
                Tell(Steps(q, goal, fromBelow: false));
                Tell(Dissonances(q));
                Tell(OutsideTheMode(q.OutsideTheModeBefore));
            }

            string held = passage.BeatsHeld == 1 ? "" : $", held {passage.BeatsHeld} beats";
            lines.Add((true, $"The cadence chord: {NameOf(passage.Arrival.Chord)}{(passage.Arrival.Chord?.LacksItsFifth == true ? ", no fifth" : "")} ({PlacesOf(new[] { passage.Arrival })}{held})"));
            Tell(WhyNotAFullCadence(q, cadence.Cadence, goal));
            Tell(MadeInstead(q));
            Tell(BeatStrength(q));
            Tell(TopVoice(q, goalTone));
            Tell(HowItIsStruck(q));
            Tell(BeginASoggetto(q.VoicesThatBeginASoggetto));
            Tell(OutsideTheMode(q.OutsideTheModeAtTheChord));

            if (passage.After is not { } after) lines.Add((true, "The beat after: the piece has ended"));
            else
            {
                lines.Add((true, $"The beat after: {NameOf(after.Chord)} ({PlacesOf(new[] { after })})"));
                Tell(WhoSingsOn(q, cadence.Cadence.Key is null ? "sing" : "play"));
                Tell(BeginASoggetto(q.VoicesThatBeginASoggettoAfter));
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

        /// <summary>"Soprano", "Soprano and Alto", "Soprano, Alto and Bass".</summary>
        private static string Names(IReadOnlyList<string> names)
            => names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

        private static readonly string[] AllOf = { "", "", "Both", "All three", "All four", "All five", "All six", "All seven", "All eight" };

        private static readonly string[] RootStands =
        {
            "is the goal note", "is a half step above the goal note", "is a whole step above the goal note", "is a minor third above the goal note",
            "is a major third above the goal note", "is a fourth above the goal note", "is a tritone from the goal note", "is a fifth above the goal note",
            "is a major third below the goal note", "is a minor third below the goal note", "is a whole step below the goal note", "is a half step below the goal note",
        };

        /// <summary>How the chord on the last beat before the cadence's chord stands to the goal note.</summary>
        private static string? ChordBefore(CadenceQualities q, string goal)
        {
            if (q.ChordBefore is not { Chord.RootName: { } root } before) return null;
            bool two = q.Passage.Before.Select(b => NameOf(b.Chord)).Distinct().Count() > 1;
            return $"{(two ? "The last chord's root" : "Its root")}, {root}, {RootStands[before.RootAboveGoal]} {goal}"
                + (before.HoldsTheGoalNote && before.RootAboveGoal != 0 ? $"; {goal} sounds in it already" : "");
        }

        /// <summary>The steps by which voices come onto the goal note at the chord, from below or from above: the
        /// note each comes from, the step's size and the voice.</summary>
        private static string? Steps(CadenceQualities q, string goal, bool fromBelow)
        {
            var said = q.StepsToTheGoal.Where(s => s.FromBelow == fromBelow).GroupBy(s => (s.From.Name, s.HalfStep, s.From.OutsideTheMode))
                .Select(g => $"{g.Key.Name}, a {(g.Key.HalfStep ? "half" : "whole")} step, in the {Names(g.Select(s => s.Voice).ToList())}{(g.Key.OutsideTheMode ? ", outside the mode" : "")}").ToList();
            return said.Count == 0 ? null : $"Step {(fromBelow ? "below" : "above")} the goal note {goal}: {string.Join("; ", said)}";
        }

        /// <summary>The dissonances of a beat or longer in the beats before the chord, the cadence's tritone first.</summary>
        private static string? Dissonances(CadenceQualities q)
        {
            var told = new List<string>();
            if (q.TritoneBefore.Count > 0) told.Add("the cadence's tritone, " + Tones(q.TritoneBefore));
            foreach (var d in q.DissonancesBefore)
            {
                string? name = d.Note.IsSuspended ? "a [suspension](glossary:suspension)" : d.Note.Dissonance switch
                {
                    DissonanceRole.PassingTone => "a [passing tone](glossary:passing-tone)",
                    DissonanceRole.NeighborTone => "a [neighbor tone](glossary:neighbor-tone-passing-tone-anticipation)",
                    DissonanceRole.Cambiata => "a [cambiata](glossary:cambiata-nota-cambiata)",
                    DissonanceRole.EscapeTone => "an [escape tone](glossary:escape-tone)",
                    DissonanceRole.Anticipation => "an [anticipation](glossary:neighbor-tone-passing-tone-anticipation)",
                    DissonanceRole.Unlicensed => "a dissonance no rule allows",
                    DissonanceRole.LeaptOrAfterRest => "a dissonance entered by a leap or after a rest",
                    _ => null,
                };
                if (name is not null) told.Add($"{d.Note.Name} in the {d.Voice}, {name}");
            }
            return told.Count == 0 ? null : "Dissonance: " + string.Join("; ", told.Distinct());
        }

        /// <summary>"G sharp (Soprano), D (Alto and Tenor)".</summary>
        private static string Tones(IEnumerable<VoiceNote> notes)
            => string.Join(", ", notes.GroupBy(x => x.Note.Name).Select(g => $"{g.Key} ({Names(g.Select(x => x.Voice).Distinct().ToList())})"));

        private static string? OutsideTheMode(IReadOnlyList<VoiceNote> notes)
            => notes.Count == 0 ? null : "Outside the mode: " + Tones(notes);

        /// <summary>What an evaded cadence or one that was not completed lacks.</summary>
        private static string? WhyNotAFullCadence(CadenceQualities q, NoteCadenceRecord cadence, string goal)
        {
            if (q.Lacks == CadenceLack.Nothing || q.LowestVoice is not { } lowest) return null;
            string what = cadence.Kind == NoteCadenceKind.NotCompleted ? "Not completed" : "Evaded";
            return q.Lacks switch
            {
                CadenceLack.LowestVoiceHasAnotherNote => $"{what}: the lowest voice, the {lowest.Voice}, has {lowest.Note.Name}, not {goal}",
                CadenceLack.LowestVoiceComesAnotherWay => $"{what}: the lowest voice, the {lowest.Voice}, does not come to {goal} from its fifth, its fourth or by step",
                _ => $"{what}: no voice rises by step to {goal}",
            };
        }

        /// <summary>C50 tenth amendment: the cadence an evaded one makes on another note.</summary>
        private static string? MadeInstead(CadenceQualities q)
        {
            if (q.MadeInstead is not { } made) return null;
            string kind = made.Kind switch
            {
                NoteCadenceKind.LowestFromTheFifth => "an [authentic cadence](glossary:authentic-cadence)",
                NoteCadenceKind.LowestStepsDownAWholeTone => "a stepwise cadence ([clausula vera](glossary:clausula-clausula-vera))",
                _ => "a [Phrygian cadence](glossary:phrygian-phrygian-dominant-phrygian-close)",
            };
            return $"It makes {kind} on {made.On.Name} instead{(made.AVoiceRisesByStep ? "" : $"; no voice rises by step to {made.On.Name}")}";
        }

        /// <summary>Whether the chord falls on a strong or a weak beat.</summary>
        private static string BeatStrength(CadenceQualities q)
        {
            var at = q.Passage.Arrival;
            return q.Beat switch
            {
                CadenceBeatStrength.FirstBeatOfTheMeasure => "On the first beat of the measure, the strongest",
                CadenceBeatStrength.StrongBeat => $"On beat {at.Beat} of {at.BeatsInMeasure}, a strong beat",
                _ => $"On beat {at.Beat} of {at.BeatsInMeasure}, a weak beat",
            };
        }

        /// <summary>The highest voice at the chord and the tone of the chord it has.</summary>
        private static string? TopVoice(CadenceQualities q, int goalTone)
            => q.TopVoice is not { } top || q.Passage.Voices.Count(v => v.At(q.Passage.Arrival.At) is not null) < 2 ? null
                : $"Top voice: the {top.Voice}, on {top.Note.Name}{PlaceIn(top.Note, q.Passage.Arrival.Chord, goalTone)}";

        /// <summary>Whether every voice strikes the chord; the voices that hold a note over or rest are named.</summary>
        private static string? HowItIsStruck(CadenceQualities q)
        {
            int all = q.Passage.Voices.Count;
            if (all < 2) return null;
            if (q.VoicesThatStrike.Count == all) return $"{(all < AllOf.Length ? AllOf[all] : $"All {all}")} voices strike it";
            var parts = new List<string>();
            if (q.VoicesThatHoldASuspension is { Count: > 0 } suspended)
                parts.Add($"the {Names(suspended)} hold{(suspended.Count == 1 ? "s" : "")} over as a [suspension](glossary:suspension)");
            if (q.VoicesThatHoldOver is { Count: > 0 } hold) parts.Add($"the {Names(hold)} hold{(hold.Count == 1 ? "s" : "")} over");
            if (q.VoicesThatRest is { Count: > 0 } rest) parts.Add($"the {Names(rest)} rest{(rest.Count == 1 ? "s" : "")}");
            parts.Add(q.VoicesThatStrike.Count switch { 0 => "no voice strikes it", 1 => $"the {q.VoicesThatStrike[0]} alone strikes it", _ => "the others strike it" });
            string said = string.Join("; ", parts);
            return char.ToUpperInvariant(said[0]) + said[1..];
        }

        private static string? BeginASoggetto(IReadOnlyList<string> voices)
            => voices.Count == 0 ? null : $"The {Names(voices)} begin{(voices.Count == 1 ? "s" : "")} a [soggetto](glossary:soggetto)";

        /// <summary>After the chord: whether the voices sing on or rest. Null where every voice rests: the heading says so.
        /// Instruments play (D608 third amendment).</summary>
        private static string? WhoSingsOn(CadenceQualities q, string sings)
        {
            var sing = q.VoicesThatSingOn; var rest = q.VoicesThatRestAfter;
            if (sing.Count == 0 || q.Passage.Voices.Count < 2) return null;
            if (rest.Count == 0) return $"Every voice {sings}s on";
            return rest.Count <= sing.Count
                ? $"The {Names(rest)} rest{(rest.Count == 1 ? "s" : "")}; the other{(sing.Count == 1 ? $" {sings}s" : $"s {sings}")} on"
                : $"The {Names(sing)} {sings}{(sing.Count == 1 ? "s" : "")} on; the others rest";
        }

        private static string PlaceIn(PassageNote note, PassageChord? chord, int goalTone)
        {
            string? tone = chord is { Root: >= 0 } ? (((note.Pitch - chord.Root) % 12 + 12) % 12) switch { 0 => "the root", 3 or 4 => "the third", 6 or 7 => "the fifth", _ => null } : null;
            if (note.Pitch % 12 != goalTone) return tone is null ? "" : ", " + tone;
            return ", the goal note" + (tone is null or "the root" ? "" : $", here {tone}");
        }
    }
}
