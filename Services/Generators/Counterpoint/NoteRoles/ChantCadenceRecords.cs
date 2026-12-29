using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>
    /// Ruling C50 eleventh amendment (2026-12-28; his "There is no cadence marker in the annotations
    /// lane either"): the cadences of a piece whose added voices follow the style's own rule (Early
    /// organum, Drone), written on its notes as <see cref="CadenceNoteReader"/> writes those of a
    /// searched piece. No plan names them: each breath of the chant ends one, and so does its end.
    /// </summary>
    public static class ChantCadenceRecords
    {
        /// <summary>The shortest rest that ends a phrase, as where the chant's phrases are told by
        /// its rests; a shorter breath stands inside one.</summary>
        private static readonly long PhraseEnd = (long)CounterpointAgentApplication.PhraseBreath;

        /// <summary>
        /// The chant and the added voices with the records of their cadences: on the note each
        /// voice strikes with the chant's last note before a breath, and on its note before that one.
        /// The cadence is an occursus where an added voice meets the chant there on its own note,
        /// otherwise a clausula of the chant. The drone has no part in it, nor has a voice that sings
        /// in unison with the chant throughout: it never left it, so it does not come to meet it.
        /// </summary>
        /// <param name="final">The mode's final.</param>
        public static (List<VoiceEvent> Chant, List<ComposedVoice> Voices) Write(
            IReadOnlyList<VoiceEvent> chant, IReadOnlyList<ComposedVoice> voices, int final)
        {
            if (chant is null) throw new ArgumentNullException(nameof(chant));
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            // The chant first, then the added voices; the drone's place is empty.
            var lines = new List<List<VoiceEvent>> { chant.OrderBy(n => n.StartChronons).ToList() };
            lines.AddRange(voices.Select(v => v.Name == "Drone" ? new List<VoiceEvent>() : v.Events.ToList()));

            var chantPitches = lines[0].ToDictionary(n => n.StartChronons, n => n.Pitch);
            var leavesTheChant = lines.Select(line => line.Any(n => chantPitches.TryGetValue(n.StartChronons, out int pitch) && pitch != n.Pitch)).ToList();

            int number = 0, next = 0;
            foreach (var part in EarlyOrganumWriter.Parts(lines[0]).ToList())
            {
                next += part.Count;
                number++;
                var last = part[^1];
                bool ends = next == lines[0].Count;
                bool phraseEnds = ends
                    || lines[0][next].StartChronons - last.StartChronons - last.LengthChronons >= PhraseEnd;

                // Where each voice strikes the arrival, and by what step it comes there (null: from a
                // silence, or not to the goal note).
                var at = lines.Select(line => line.FindIndex(n => n.StartChronons == last.StartChronons)).ToList();
                bool Led(int v) => at[v] > 0 && lines[v][at[v] - 1].StartChronons >= part[0].StartChronons;
                int? Step(int v) => at[v] >= 0 && Led(v) && Mod12(lines[v][at[v]].Pitch - last.Pitch) == 0
                    ? lines[v][at[v]].Pitch - lines[v][at[v] - 1].Pitch : null;
                bool meets = Enumerable.Range(1, voices.Count).Any(v => leavesTheChant[v] && at[v] >= 0 && lines[v][at[v]].Pitch == last.Pitch);
                bool rises = Enumerable.Range(0, lines.Count).Any(v => Step(v) is 1 or 2);

                for (int v = 0; v < lines.Count; v++)
                {
                    if (at[v] < 0) continue;
                    var note = lines[v][at[v]];
                    var cadence = new NoteCadenceRecord(number, NoteCadencePlace.Arrival,
                        meets ? NoteCadenceKind.Occursus : NoteCadenceKind.Clausula,
                        rises, Suspension: false, Full: phraseEnds, Evaded: false, EndsThePiece: ends, AtALineEnding: false,
                        Mod12(last.Pitch), Mod12(last.Pitch - final),
                        Mod12(note.Pitch - last.Pitch) != 0 ? NoteCadenceVoicePart.StrikesAnotherNote : Step(v) switch
                        {
                            1 or 2 => NoteCadenceVoicePart.RisesByStep,
                            -1 or -2 => NoteCadenceVoicePart.FallsByStep,
                            _ => NoteCadenceVoicePart.ReachesTheGoal,
                        },
                        Mod12(note.Pitch - last.Pitch), SingsThrough: false, NotesBeforeArrival: 0);
                    var binding = v == 0 ? NoteBindingKind.Chant : NoteBindingKind.StylesRule;
                    lines[v][at[v]] = Recorded(note, binding, cadence);
                    if (Led(v))
                        lines[v][at[v] - 1] = Recorded(lines[v][at[v] - 1], binding,
                            cadence with { Place = NoteCadencePlace.LastBeforeArrival, NotesBeforeArrival = 1 });
                }
            }
            return (lines[0], voices.Select((v, i) => v.Name == "Drone" ? v : v with { Events = lines[i + 1] }).ToList());
        }

        /// <summary>The note with its cadence. Nothing weighed the note, so the record holds no
        /// tension and no charge.</summary>
        private static VoiceEvent Recorded(VoiceEvent note, NoteBindingKind binding, NoteCadenceRecord cadence) => note with
        {
            Annotation = new NoteAnnotationRecord(note.Pitch, note.StartChronons, note.LengthChronons,
                binding, ShapeDrawn: 255, WrittenAgainstGiven: -1, TensionAtAdmission: 0, TensionCeiling: 0,
                Array.Empty<NoteChargeEntry>(), cadence),
        };

        private static int Mod12(int semitones) => ((semitones % 12) + 12) % 12;
    }
}
