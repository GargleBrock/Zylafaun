using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Chords;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D178 second amendment (his order 2026-12-17: "It should indicate the chord state, but,
    /// for example, allow me to click the minus button to change it to a minor chord or change
    /// the inversion"): a chord placed in the roll takes the Chords palette's quality and
    /// position keys. The change is worked out by <see cref="ChordQualityAndPosition"/>; this
    /// file writes it into the chord's own tones, in one undo step.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>
        /// Writes <paramref name="change"/> into <paramref name="chord"/>: each tone takes its new
        /// pitch and spelling where it stands, so the chord stays the event it was (selected, in
        /// Edit Chord, tied). A tone whose pitch changes loses a tie of its own to a plain note
        /// (D445 first amendment), as a tone dragged to a new pitch does; the chord's tied
        /// segments take the change (D386). The chord sounds once, as a pitch key sounds what it
        /// moves. Returns false when this lane does not hold the chord's channel, which is how
        /// the caller finds the lane that does.
        /// </summary>
        public bool TryChangePlacedChord(ZyChord chord, ChangedChord change, string description)
        {
            if (chord == null || change == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;

            var vm = GetPianoRollViewModel();
            var tones = chord.Notes.ToList();
            if (tones.Count != change.Pitches.Count)
            {
                if (vm != null) vm.StatusText = "The chord changed before the key was pressed; nothing changed.";
                return true;
            }

            var edit = BeginEdit("Change chord", chord.Channel);
            for (int i = 0; i < tones.Count; i++)
            {
                var tone = tones[i];
                if (tone.MidiNoteNum != change.Pitches[i])
                {
                    SeverChordToneTiesToNotes(chord, TieFlags.Both, tone);   // found at the old pitch
                    tone.MidiNoteNum = change.Pitches[i];
                }
                tone.Accidental = change.Spellings[i];
            }
            chord.RootMidiNoteNum = change.Reading.RootMidiNoteNum;
            chord.Inversion = change.Reading.Inversion;
            PropagateChordToTiedSegments(chord);   // D386
            edit?.Commit();

            // The Notation redraws on a bar's announcement; a pitch changed in place makes none
            // of its own (row 0pr82).
            var chain = chord.Tie == TieFlags.None ? new List<ZyChord> { chord } : CollectTiedChordChain(chord);
            AnnouncePitchChanges(chain.SelectMany(c => c.Notes), GetMeasuresList());
            RenderContent();
            PreviewNotesTimed(chord.Notes);

            if (ReferenceEquals(_editChord, chord)) ChordInEditChanged(chord);
            else vm?.NotifyPlacedChordChanged();
            if (_openEventDialog?.CurrentEvent is { } shown && ReferenceEquals(shown, chord))
                _openEventDialog.UpdateEvent(chord);

            if (vm != null) vm.StatusText = description;
            try
            {
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Chord changed: ch{chord.Channel} [{string.Join(" ", chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p))}], " +
                    $"{change.Reading.QualityName}, inversion {change.Reading.Inversion}.");
            }
            catch { }
            return true;
        }
    }
}
