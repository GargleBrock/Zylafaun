using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>One cadence of a piece: where it arrives, in which measure, and what it is.</summary>
    public sealed record CompositionCadence(ulong Arrival, int MeasureNumber, NoteCadenceRecord Cadence,
        CadenceSuspension? Suspension = null);

    /// <summary>The suspension that prepares a cadence: the measure its dissonance begins in, and
    /// its figure against the lowest voice ("4-3"); null where it is dissonant only against
    /// another voice.</summary>
    public sealed record CadenceSuspension(int MeasureNumber, string? Figure);

    /// <summary>
    /// C50 sixth amendment (his order 2026-12-15: "At each cadence's final events, place a small
    /// square box"): the cadences of a composition, read from the notes struck at their arrivals
    /// (<see cref="NoteCadenceRecord"/>). Nothing is stored beside the notes, so a cadence whose
    /// notes are moved or deleted moves or goes with them.
    /// </summary>
    public static class CompositionCadences
    {
        /// <summary>The cadences in order of arrival.</summary>
        public static List<CompositionCadence> Read(Composition? composition)
        {
            var found = new List<CompositionCadence>();
            if (composition == null) return found;
            var notes = composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().ToList();
            var struck = notes
                .Where(n => n.Annotation?.Cadence is { Place: NoteCadencePlace.Arrival } && !n.Tie.HasFlag(TieFlags.Left));
            // One note of an arrival moved by hand is not a second cadence: the moment most of
            // the arrival's notes stand at is the arrival. (Two pieces in one score may both
            // have a first cadence; theirs lie further apart.)
            ulong near = 2 * ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            foreach (var group in struck.GroupBy(n => (n.AbsoluteStartTime, n.Annotation!.Cadence!.Number))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.AbsoluteStartTime))
            {
                ulong at = group.Key.AbsoluteStartTime;
                if (found.Any(c => c.Cadence.Number == group.Key.Number
                    && (c.Arrival > at ? c.Arrival - at : at - c.Arrival) <= near)) continue;
                var cadence = group.First().Annotation!.Cadence!;
                found.Add(new CompositionCadence(at, group.First().MeasureNumber, AsItStands(notes, at, cadence),
                    cadence.Suspension ? SuspensionOf(notes, at, cadence) : null));
            }
            return found.OrderBy(c => c.Arrival).ToList();
        }

        /// <summary>The kind of cadence the notes make now, and whether a voice still rises by step to the goal. The
        /// record beside a note tells it as composed; an edit does not touch it (C50 tenth amendment).</summary>
        internal static NoteCadenceRecord AsItStands(List<ZyNote> notes, ulong arrival, NoteCadenceRecord cadence)
        {
            if (cadence.Kind is NoteCadenceKind.Occursus or NoteCadenceKind.Clausula) return ChantCadenceAsItStands(notes, arrival, cadence);
            // Where only one voice's line ends, the voices are those whose notes belong to the cadence.
            var voices = notes.GroupBy(n => n.Channel)
                .Where(staff => !cadence.AtALineEnding || staff.Any(n => n.Annotation?.Cadence?.Number == cadence.Number))
                .Select(staff => AtTheArrival(staff, arrival)).ToList();
            var kind = CadenceNoteReader.KindOf(voices, cadence.GoalPitchClass);
            bool rises = voices.Any(v => CadenceNoteReader.MovesTo(v, cadence.GoalPitchClass) is 1 or 2);
            // In tonal music the chords tell the kind, whatever notes the bass passes through between them: it stays as
            // composed while the bass has the goal note. The bass is the staff that lies lowest, for another may dip below it.
            if (cadence.Key is not null && notes.GroupBy(n => n.Channel).Where(staff => AtTheArrival(staff, arrival).Pitch is not null)
                    .MinBy(staff => staff.Average(n => n.MidiNoteNum)) is { } bass && (AtTheArrival(bass, arrival).Pitch - cadence.GoalPitchClass) % 12 == 0)
                return cadence with { AVoiceRisesByStep = rises };
            bool completed = rises && kind is NoteCadenceKind.LowestFromTheFifth or NoteCadenceKind.LowestFromTheFourth
                or NoteCadenceKind.LowestStepsDownAWholeTone or NoteCadenceKind.LowestStepsDownASemitone;
            bool turnedAway = cadence.Evaded && cadence.Kind != NoteCadenceKind.LowestGoesElsewhere;
            return cadence with { Kind = kind, AVoiceRisesByStep = rises, Evaded = kind == NoteCadenceKind.LowestGoesElsewhere || turnedAway && !completed };
        }

        /// <summary>The same for a cadence of the chant (C50 eleventh amendment): on the note the chant has at the
        /// arrival now, an occursus where an added voice sings that very note, otherwise a clausula. A voice in unison
        /// with the chant throughout does not come to meet it (ruling C218). As composed where the chant is not
        /// sung there.</summary>
        private static NoteCadenceRecord ChantCadenceAsItStands(List<ZyNote> notes, ulong arrival, NoteCadenceRecord cadence)
        {
            var staves = notes.GroupBy(n => n.Channel).ToList();
            List<IGrouping<int, ZyNote>> SungBy(NoteBindingKind binding) =>
                staves.Where(staff => staff.Any(n => n.Annotation?.Binding == binding)).ToList();
            var chantStaves = SungBy(NoteBindingKind.Chant);
            var chant = chantStaves.Select(staff => AtTheArrival(staff, arrival)).ToList();
            if (chant.FirstOrDefault(v => v.Pitch is not null).Pitch is not int last) return cadence;
            var chantNotes = chantStaves.SelectMany(staff => staff).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToHashSet();
            var added = SungBy(NoteBindingKind.StylesRule)
                .Where(staff => staff.Any(n => !chantNotes.Contains((n.AbsoluteStartTime, n.MidiNoteNum))))
                .Select(staff => AtTheArrival(staff, arrival)).ToList();
            int goal = last % 12;
            return cadence with
            {
                Kind = added.Any(v => v.Struck && v.Pitch == last) ? NoteCadenceKind.Occursus : NoteCadenceKind.Clausula,
                AVoiceRisesByStep = chant.Concat(added).Any(v => CadenceNoteReader.MovesTo(v, goal) is 1 or 2),
                GoalPitchClass = goal,
                GoalAboveFinal = (cadence.GoalAboveFinal + goal - cadence.GoalPitchClass + 12) % 12,
            };
        }

        private static CadenceNoteReader.AtArrival AtTheArrival(IEnumerable<ZyNote> staff, ulong arrival)
        {
            static ulong End(ZyNote n) => n.AbsoluteStartTime + (n.MetricChronons ?? 0);
            if (staff.FirstOrDefault(n => n.AbsoluteStartTime <= arrival && End(n) > arrival) is not { } note) return new(null, false, null);
            bool struck = note.AbsoluteStartTime == arrival && !note.Tie.HasFlag(TieFlags.Left);
            return new(note.MidiNoteNum, struck, struck ? staff.FirstOrDefault(n => End(n) == arrival)?.MidiNoteNum : null);
        }

        /// <summary>The goal note held as a suspension in the voice that then rises onto it, read
        /// where its dissonance begins; null when the note is no longer there.</summary>
        private static CadenceSuspension? SuspensionOf(List<ZyNote> notes, ulong arrival, NoteCadenceRecord cadence)
        {
            static ulong End(ZyNote n) => n.AbsoluteStartTime + (n.MetricChronons ?? 0);
            var last = notes.Where(n => n.AbsoluteStartTime < arrival
                    && n.Annotation?.Cadence is { VoicePart: NoteCadenceVoicePart.RisesByStep } c && c.Number == cadence.Number
                    && (n.MidiNoteNum - cadence.GoalPitchClass) % 12 == 0
                    && CounterpointNoteRole.Read(n.Role)?.Dissonance is DissonanceRole.Suspension76
                        or DissonanceRole.Suspension43 or DissonanceRole.Suspension23 or DissonanceRole.Suspension98)
                .MaxBy(n => n.AbsoluteStartTime);
            if (last == null) return null;

            // The whole held note: a note tied over a bar line is stored in parts.
            ulong from = last.AbsoluteStartTime;
            var parts = notes.Where(n => n.Channel == last.Channel && n.MidiNoteNum == last.MidiNoteNum).ToList();
            for (var part = last; part != null && part.Tie.HasFlag(TieFlags.Left);)
            {
                part = parts.FirstOrDefault(n => End(n) == from);
                if (part != null) from = part.AbsoluteStartTime;
            }

            var others = notes.Where(n => n.Channel != last.Channel && n.AbsoluteStartTime < End(last) && End(n) > from).ToList();
            CadenceSuspension? against = null, againstAny = null;   // the lowest voice; any voice
            bool dissonant = false, dissonantAny = false;
            // Heard at the half notes: a passing note between them begins no suspension.
            foreach (ulong t in others.Select(n => n.AbsoluteStartTime).Append(from)
                .Where(t => t >= from && t % (ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2) == 0).Distinct().Order())
            {
                var sounding = others.Where(n => n.AbsoluteStartTime <= t && End(n) > t).ToList();
                if (sounding.Count == 0) { dissonant = dissonantAny = false; continue; }
                int measure = notes.First(n => n.AbsoluteStartTime <= t && End(n) > t).MeasureNumber;
                string? figure = Figure(last.MidiNoteNum, sounding.Min(n => n.MidiNoteNum));
                if (figure != null && !dissonant) against = new CadenceSuspension(measure, figure);
                dissonant = figure != null;
                bool any = sounding.Any(n => Figure(last.MidiNoteNum, n.MidiNoteNum) is { } f && f != "4-3");
                if (any && !dissonantAny) againstAny = new CadenceSuspension(measure, null);
                dissonantAny = any;
            }
            return against ?? againstAny ?? new CadenceSuspension(last.MeasureNumber, null);
        }

        /// <summary>The suspension's figure between the held note and another, or null where the
        /// two are no suspension's dissonance.</summary>
        private static string? Figure(int held, int other)
        {
            int apart = Math.Abs(held - other) % 12;
            return held < other ? apart is 1 or 2 ? "2-3" : null : apart switch
            {
                10 or 11 => "7-6",
                5 => "4-3",
                1 or 2 => "9-8",
                _ => null,
            };
        }

        /// <summary>Whether any note of the piece belongs to a cadence.</summary>
        public static bool Any(Composition? composition)
            => composition != null && composition.Measures.SelectMany(m => m.GetAllEvents())
                .Any(e => e is ZyNote { Annotation.Cadence: not null });
    }
}
