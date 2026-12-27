using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>One note of a phrase shown in notation: where it stands, how long it is, its pitch.</summary>
    public readonly record struct NotatedNote(ulong Start, ulong Length, int Pitch);

    /// <summary>
    /// D508 eleventh and fifteenth amendments: a phrase the Navigator shows in notation on a node's
    /// face, marks and plays. A section of the Cantus shows the phrase its soggetto was taken from
    /// (<see cref="SoggettoPhraseRecord"/>); a voice's phrase shows its own notes
    /// (<see cref="VoicePhraseNotation"/>). The same phrase is always the same object.
    /// </summary>
    public interface INotatedPhrase
    {
        /// <summary>The phrase in words, for the Inspector: "Phrase 3 of the Cantus", "Alto 4".</summary>
        string Title { get; }

        /// <summary>Its notes in time order.</summary>
        IReadOnlyList<NotatedNote> Notes { get; }

        /// <summary>True for a note of the soggetto, counted from 0: it is shown blue.</summary>
        bool IsOfTheSoggetto(int note);

        /// <summary>The staff of the piece the phrase is sung on; null for a phrase of the Cantus,
        /// which need not sound in the piece.</summary>
        int? Channel => null;

        /// <summary>The measures of the score the phrase stands in, from the one its first note
        /// starts in; null for bars of four crotchets.</summary>
        IReadOnlyList<(ulong Start, ulong Length, TimeSignature Time)>? Measures => null;
    }

    /// <summary>
    /// D508 fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): the
    /// notes a voice sings in one of its phrases, as they stand in the score now.
    /// </summary>
    public sealed class VoicePhraseNotation(string title, int channel, IReadOnlyList<NotatedNote> notes,
        IReadOnlySet<int> soggettoNotes, IReadOnlyList<(ulong Start, ulong Length, TimeSignature Time)> measures) : INotatedPhrase
    {
        public string Title { get; } = title;
        public IReadOnlyList<NotatedNote> Notes { get; } = notes;
        public int? Channel { get; } = channel;
        public IReadOnlyList<(ulong Start, ulong Length, TimeSignature Time)>? Measures { get; } = measures;

        /// <summary>Which of <see cref="Notes"/> are the soggetto, counted from 0.</summary>
        public IReadOnlySet<int> SoggettoNotes { get; } = soggettoNotes;

        public bool IsOfTheSoggetto(int note) => SoggettoNotes.Contains(note);

        /// <summary>True where the other has the same notes, blue ones and measures, on the same staff.</summary>
        public bool IsWrittenAs(VoicePhraseNotation? other) => other is not null && Title == other.Title && Channel == other.Channel
            && Notes.SequenceEqual(other.Notes) && SoggettoNotes.SetEquals(other.SoggettoNotes) && Measures!.SequenceEqual(other.Measures!);
    }

    /// <summary>
    /// D508 sixteenth amendment (2026-12-26): what the notes of a voice's phrase hold of one entry
    /// planned for the voice.
    /// </summary>
    /// <param name="Start">Where its first note in the phrase stands, counted from the tree's beginning.</param>
    /// <param name="SoggettoNotes">How many of the phrase's notes are the soggetto; 0 where the entry was
    /// given up, or no planned note was written at its planned pitch.</param>
    /// <param name="IntervalSemitones">The entry's first note against the soggetto's as first stated; null where it is not known.</param>
    /// <param name="BeganIn">The phrase the voice began the soggetto in, where that is an earlier one.</param>
    public sealed record SoggettoEntry(ulong Start, int SoggettoNotes, int? IntervalSemitones,
        bool GivenUp = false, bool NotAllAtPlannedPitch = false, string? BeganIn = null);
}
