using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>How strong the beat is on which a cadence's chord falls.</summary>
    public enum CadenceBeatStrength
    {
        /// <summary>The first beat of its measure, the strongest.</summary>
        FirstBeatOfTheMeasure,
        /// <summary>The beat that begins the second half of a measure with an even number of beats, four or more
        /// (beat 3 of 4, beat 4 of 6); in a measure of nine or fifteen beats, a later beat that begins a group of three.</summary>
        StrongBeat,
        WeakBeat,
    }

    /// <summary>What an evaded cadence, or one planned and not completed, lacks.</summary>
    public enum CadenceLack
    {
        Nothing,
        /// <summary>The lowest voice has another note than the goal note.</summary>
        LowestVoiceHasAnotherNote,
        /// <summary>The lowest voice comes to the goal note neither from its fifth, nor from its fourth, nor by step.</summary>
        LowestVoiceComesAnotherWay,
        NoVoiceRisesByStep,
    }

    /// <summary>A note with the name of the voice that sings it.</summary>
    public sealed record VoiceNote(string Voice, PassageNote Note);

    /// <summary>A voice's step onto the goal note at the cadence's chord: the note it comes from.</summary>
    public sealed record StepToTheGoal(string Voice, PassageNote From, bool FromBelow, bool HalfStep);

    /// <summary>The chord on the last beat before the cadence's chord, against the goal note.</summary>
    /// <param name="RootAboveGoal">The semitones from the goal note up to the chord's root, 0 to 11: 7 = the fifth above.</param>
    /// <param name="HoldsTheGoalNote">Whether the goal note sounds in that chord already.</param>
    public sealed record ChordBeforeTheGoal(PassageChord Chord, int RootAboveGoal, bool HoldsTheGoalNote);

    /// <summary>The cadence an evaded one makes on another note: its kind, the lowest voice's note, and whether a
    /// voice rises by step to that note.</summary>
    public sealed record CadenceMadeInstead(NoteCadenceKind Kind, PassageNote On, bool AVoiceRisesByStep);

    /// <summary>
    /// Ruling C50 thirteenth amendment (2026-12-28, his words of the summaries a cadence box tells: "not only for
    /// the user, but for the system"). What bears on a cadence's quality, as values a caller with no window can
    /// read: the strength of the beat its chord falls on, how the chord before stands to the goal note, the steps
    /// onto the goal note, the dissonances before it, what an evaded cadence lacks and makes instead, the top
    /// voice, which voices strike the chord, and which sing on after it. Read from the notes as they stand;
    /// nothing is stored. <see cref="Views.CadencePassageWords"/> makes the box's words from these values alone.
    /// </summary>
    public sealed record CadenceQualities(
        CadencePassage Passage,
        CadenceBeatStrength Beat,
        ChordBeforeTheGoal? ChordBefore,
        IReadOnlyList<StepToTheGoal> StepsToTheGoal,
        IReadOnlyList<VoiceNote> TritoneBefore,
        IReadOnlyList<VoiceNote> DissonancesBefore,
        IReadOnlyList<VoiceNote> OutsideTheModeBefore,
        CadenceLack Lacks,
        VoiceNote? LowestVoice,
        CadenceMadeInstead? MadeInstead,
        VoiceNote? TopVoice,
        IReadOnlyList<string> VoicesThatStrike,
        IReadOnlyList<string> VoicesThatHoldOver,
        IReadOnlyList<string> VoicesThatHoldASuspension,
        IReadOnlyList<string> VoicesThatRest,
        IReadOnlyList<string> VoicesThatBeginASoggetto,
        IReadOnlyList<VoiceNote> OutsideTheModeAtTheChord,
        IReadOnlyList<string> VoicesThatSingOn,
        IReadOnlyList<string> VoicesThatRestAfter,
        IReadOnlyList<string> VoicesThatBeginASoggettoAfter)
    {
        /// <summary>The qualities of a cadence of the piece; null where its passage cannot be read.</summary>
        public static CadenceQualities? Read(Composition? composition, CompositionCadence cadence)
            => CadencePassage.Read(composition, cadence) is { } passage ? Of(passage, cadence) : null;

        /// <summary>The strength of beat <paramref name="beat"/>, counted from 1, in a measure of <paramref name="beats"/>.</summary>
        public static CadenceBeatStrength StrengthOf(int beat, int beats)
        {
            if (beat <= 1) return CadenceBeatStrength.FirstBeatOfTheMeasure;
            bool strong = beats >= 4 && beats % 2 == 0 ? beat == beats / 2 + 1 : beats > 3 && beats % 3 == 0 && (beat - 1) % 3 == 0;
            return strong ? CadenceBeatStrength.StrongBeat : CadenceBeatStrength.WeakBeat;
        }

        public static CadenceQualities Of(CadencePassage passage, CompositionCadence cadence)
        {
            var record = cadence.Cadence;
            int goal = ((record.GoalPitchClass % 12) + 12) % 12;
            ulong arrival = passage.Arrival.At;
            var atChord = passage.Voices.Select(v => (Voice: v, Note: v.At(arrival))).ToList();
            var sounding = atChord.Where(x => x.Note is not null).Select(x => new VoiceNote(x.Voice.Name, x.Note!)).ToList();

            var steps = atChord.Where(x => x.Note is { } to && to.Start == arrival && to.Pitch % 12 == goal && x.Voice.Before(to) is not null)
                .Select(x => (x.Voice, From: x.Voice.Before(x.Note!)!, Rise: x.Note!.Pitch - x.Voice.Before(x.Note!)!.Pitch))
                .Where(x => Math.Abs(x.Rise) is 1 or 2)
                .Select(x => new StepToTheGoal(x.Voice.Name, x.From, x.Rise > 0, Math.Abs(x.Rise) == 1)).ToList();

            List<VoiceNote> tritone = new(), dissonances = new(), outsideBefore = new();
            ChordBeforeTheGoal? chordBefore = null;
            if (passage.Before.Count > 0)
            {
                ulong from = passage.Before[0].At, beat = arrival - passage.Before[^1].At;
                foreach (var voice in passage.Voices)
                    foreach (var note in voice.Notes.Where(n => n.End > from && n.Start < arrival))
                    {
                        if (note.OutsideTheMode && !steps.Any(s => s.From == note)) outsideBefore.Add(new(voice.Name, note));
                        // A dissonance shorter than a beat is not counted.
                        if (note.End - note.Start < beat || note.Dissonance == DissonanceRole.None) continue;
                        // The suspension that prepares the cadence is the cadence's own (CompositionCadence.Suspension).
                        if (note.IsSuspended && cadence.Suspension is not null && note.Pitch % 12 == goal) continue;
                        (note.Dissonance == DissonanceRole.CadentialTritone ? tritone : dissonances).Add(new(voice.Name, note));
                    }
                if (passage.Before[^1].Chord is { Root: >= 0 } chord)
                    chordBefore = new ChordBeforeTheGoal(chord, (chord.Root - goal + 12) % 12, chord.Tones.Contains(goal));
            }

            // Where two voices share the lowest note, the lower staff's is the lowest voice.
            var lowest = Enumerable.Reverse(sounding).OrderBy(x => x.Note.Pitch).FirstOrDefault();
            var lacks = CadenceLack.Nothing;
            if (lowest is not null && (record.Evaded || record.Kind == NoteCadenceKind.NotCompleted))
                lacks = lowest.Note.Pitch % 12 != goal ? CadenceLack.LowestVoiceHasAnotherNote
                    : record.AVoiceRisesByStep ? CadenceLack.LowestVoiceComesAnotherWay : CadenceLack.NoVoiceRisesByStep;

            bool Struck(PassageNote? n) => n is not null && n.Start == arrival;
            bool Held(PassageNote? n) => n is not null && n.Start < arrival;
            List<string> Voices(Func<PassageNote?, bool> which) => atChord.Where(x => which(x.Note)).Select(x => x.Voice.Name).ToList();
            List<string> Begin(ulong at) => passage.Voices.Where(v => v.At(at) is { } n && n.Start == at && n.BeginsASoggetto).Select(v => v.Name).ToList();

            var after = passage.After;
            return new CadenceQualities(passage,
                StrengthOf(passage.Arrival.Beat, passage.Arrival.BeatsInMeasure),
                chordBefore, steps, tritone, dissonances, outsideBefore,
                lacks, lowest, InsteadOf(passage, record, goal),
                sounding.Count == 0 ? null : sounding.MaxBy(x => x.Note.Pitch),
                Voices(Struck), Voices(n => Held(n) && !n!.IsSuspended), Voices(n => Held(n) && n!.IsSuspended), Voices(n => n is null),
                Begin(arrival),
                sounding.Where(x => x.Note.OutsideTheMode).ToList(),
                after is null ? new List<string>() : passage.Voices.Where(v => v.At(after.At) is not null).Select(v => v.Name).ToList(),
                after is null ? new List<string>() : passage.Voices.Where(v => v.At(after.At) is null).Select(v => v.Name).ToList(),
                after is null ? new List<string>() : Begin(after.At));
        }

        /// <summary>C50 tenth amendment: an evaded cadence, or one not completed, whose chord is that of another
        /// cadence: the lowest voice falls a fifth (or rises a fourth) from the root of the major triad on the fifth
        /// above, or steps down while a voice rises by step to the same tone.</summary>
        private static CadenceMadeInstead? InsteadOf(CadencePassage passage, NoteCadenceRecord cadence, int goal)
        {
            if (!cadence.Evaded && cadence.Kind != NoteCadenceKind.NotCompleted || passage.Before.Count == 0) return null;
            var moves = passage.Voices.Select(v => (v, Note: v.At(passage.Arrival.At))).Where(x => x.Note is not null)
                .Select(x => (Note: x.Note!, From: x.Note!.Start == passage.Arrival.At ? x.v.Before(x.Note) : null)).ToList();
            if (passage.Arrival.Chord is not { Lowest: null, Major: not null } chord || chord.Root == goal) return null;
            var lowest = moves.MinBy(m => m.Note.Pitch);
            if (lowest.From is null) return null;
            bool rises = moves.Any(m => m.From is not null && m.Note.Pitch % 12 == chord.Root && m.Note.Pitch - m.From.Pitch is 1 or 2);
            NoteCadenceKind? made = (lowest.Note.Pitch - lowest.From.Pitch) switch
            {
                -7 or 5 when passage.Before[^1].Chord is { Lowest: null, Major: true } from && from.Root == (chord.Root + 7) % 12 => NoteCadenceKind.LowestFromTheFifth,
                -2 when rises => NoteCadenceKind.LowestStepsDownAWholeTone,
                -1 when rises => NoteCadenceKind.LowestStepsDownASemitone,
                _ => null,
            };
            return made is { } kind ? new CadenceMadeInstead(kind, lowest.Note, rises) : null;
        }
    }
}
