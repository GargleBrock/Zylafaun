using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D555 (his order 2026-11-28): the keypad's Pitches page — the letter keys A to G and the
    /// five accidental keys — acting on what this lane has selected; and D539 first amendment
    /// (the same order): Shift with the Up or Down arrow moves the selection to the channel
    /// below or above.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>True when the selection holds a note, a rest or an artifact: what a letter key acts on.</summary>
        internal bool HasPitchLetterTargets => _selectedEvents.Any(IsPitchLetterTarget);

        /// <summary>True when the selection holds a note: what an accidental key acts on.</summary>
        internal bool HasSelectedNotes => _selectedEvents.Any(e => e is ZyNote);

        private static bool IsPitchLetterTarget(ChannelEvent e) => e is ZyNote or ZyRest or ZyArtifact;

        /// <summary>The composition the lane edits, or null in an asset's or an input workspace.</summary>
        private Composition? EditedComposition()
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && (vm.IsAssetMode || vm.IsInputMode)) return null;
            return Composition;
        }

        /// <summary>
        /// D555 first and second amendments: how <paramref name="note"/> is written, as the
        /// Notation draws it (its own spelling when given by hand, else the key's): its letter
        /// (0 = C … 6 = B), and the accidental (−2 … +2, 0 a natural) the keypad shows for it,
        /// or null for none. D555 third amendment as he restated it (2026-11-30, "The keypad
        /// should show implicit accidentals. If we're in B-flat major and I select a B that
        /// has no explicit accidental, it should highlight flat because it's in the key
        /// signature"): a flat, sharp or double whenever the note is written with it, whether
        /// a sign stands on the note or the key signature or an earlier note of the bar
        /// supplies it; a natural where the note is natural against the key signature (B
        /// natural in B flat major) or takes back a sharp, flat or double written earlier in
        /// its bar on the same letter in the same octave. A natural given with the natural key
        /// to a note that needs none shows nothing (his report the same morning: in B flat
        /// major an F given a sharp and then a natural kept the natural key lit). Null when
        /// the lane has no measures.
        /// </summary>
        internal (int Letter, int? Accidental)? WrittenNameOf(ZyNote note)
        {
            var measures = GetMeasuresList();
            if (measures == null) return null;
            try
            {
                var letters = LettersAt(note, measures);
                var (letter, octave, offset) = Services.Notation.CompositionToAlphaTab
                    .WrittenPitch(note, note.MidiNoteNum, letters);
                if (offset != 0) return (letter, offset);
                bool natural = letters.AlterationOf(letter) != 0
                               || (AccidentalOfTheLastNoteAtItsPlace(note, letter, octave, measures) ?? 0) != 0;
                return (letter, natural ? 0 : null);
            }
            catch { return null; }
        }

        /// <summary>
        /// D555 fourth amendment (his order 2026-11-30: "clicking the highlighted flat key
        /// should turn the flat off; since we're in B-flat major, we will need a natural sign
        /// there"): the accidental <paramref name="note"/> takes when the key lit for it,
        /// <paramref name="lit"/>, is pressed. A flat, sharp or double off leaves the letter's
        /// natural. A natural off gives the note back the accidental in force at its place:
        /// the one written earlier in its bar on the same letter in the same octave, else the
        /// key signature's (a natural is lit only where one of the two is a sharp or a flat).
        /// </summary>
        private int AccidentalAfterTurningOff(ZyNote note, int lit, IReadOnlyList<Measure> measures)
        {
            if (lit != 0) return 0;
            var letters = LettersAt(note, measures);
            var (letter, octave, _) = Services.Notation.CompositionToAlphaTab
                .WrittenPitch(note, note.MidiNoteNum, letters);
            int earlier = AccidentalOfTheLastNoteAtItsPlace(note, letter, octave, measures) ?? 0;
            return earlier != 0 ? earlier : letters.AlterationOf(letter);
        }

        /// <summary>
        /// D555 third amendment: the accidental (−2 … +2, 0 natural) written on the last note
        /// before <paramref name="note"/> in its bar, on its channel, on
        /// <paramref name="letter"/> in <paramref name="octave"/>; null when no note stands
        /// there before it. A chord's tones count. A note tied in at the bar's start is passed
        /// over: it is drawn with no sign and its accidental does not last into the bar, as in
        /// the Notation (<c>CompositionToAlphaTab.ChantAccidentalMode</c>).
        /// </summary>
        private int? AccidentalOfTheLastNoteAtItsPlace(ZyNote note, int letter, int octave, IReadOnlyList<Measure> measures)
        {
            var bar = note.OwningBar ?? note.OwningChord?.OwningBar;
            if (bar == null) return null;
            ulong start = note.OwningChord?.StartTime ?? note.StartTime;
            int? last = null;
            foreach (var earlier in bar.Events.SoundingNotes().Where(n => n.StartTime < start).OrderBy(n => n.StartTime))
            {
                if (earlier.TiedLeft && earlier.StartTime == 0) continue;
                var (itsLetter, itsOctave, itsOffset) = Services.Notation.CompositionToAlphaTab
                    .WrittenPitch(earlier, earlier.MidiNoteNum, LettersAt(earlier, measures));
                if (itsLetter == letter && itsOctave == octave) last = itsOffset;
            }
            return last;
        }

        /// <summary>The key in force for <paramref name="evt"/>: the letters its channel is written with there.</summary>
        private StaffLetterMap LettersAt(ChannelEvent evt, IReadOnlyList<Measure> measures)
        {
            var composition = EditedComposition();
            if (composition != null)
                return StaffLetterMap.Resolve(composition, evt.Channel, evt.AbsoluteStartTime);
            return StaffLetterMap.ResolveForAsset(measures, evt.Channel, evt.AbsoluteStartTime,
                GetPianoRollViewModel()?.SourceAssetTemplate);
        }

        /// <summary>
        /// D555: a letter key (<paramref name="letter"/> 0 = C … 6 = B). Every selected note,
        /// rest and artifact becomes a note of that letter, each keeping its own length: the
        /// letter's pitch under the key signature in force there (in G major the F key makes F
        /// sharp), in the octave nearest the pitch the note had — for a rest or an artifact,
        /// the pitch D452 gives it (the note before it on its channel, else the first after,
        /// else middle C). Chords keep their pitches. One undo step; the new notes stay
        /// selected and sound. Returns how many events became or stayed notes of that letter.
        /// </summary>
        internal int ApplyPitchLetter(int letter)
        {
            if (letter < 0 || letter > 6) return 0;
            var targets = _selectedEvents.Where(IsPitchLetterTarget).Distinct(ReferenceEqualityComparer.Instance)
                .Cast<ChannelEvent>().OrderBy(e => e.Channel).ThenBy(e => e.AbsoluteStartTime).ToList();
            var measures = GetMeasuresList();
            if (targets.Count == 0 || measures == null) return 0;

            string name = PitchLetterKeys.NameOf(letter);
            var edit = BeginEdit(targets.Count == 1 ? $"Pitch {name}" : $"Pitch {name} on {targets.Count} events",
                targets.Select(e => e.Channel).Distinct());

            // Rests and artifacts become notes first (D452's change, the pitch of the note
            // before them), so each has a pitch to take the nearest octave from.
            var notes = targets.OfType<ZyNote>().ToList();
            var others = targets.Where(e => e is not ZyNote).ToList();
            var kept = new List<ChannelEvent>();
            if (others.Count > 0)
            {
                var result = EventKindChange.Change(measures, others, EventKind.Note);
                foreach (var (_, made) in result.Changed)
                {
                    if (made is ZyNote placed)
                    {
                        notes.Add(placed);
                        try { SplitNoteAtBarLinesIfMetric(placed); } catch { }
                    }
                }
                var replaced = new HashSet<ChannelEvent>(result.Changed.Select(c => c.Old), ReferenceEqualityComparer.Instance);
                kept.AddRange(others.Where(e => !replaced.Contains(e)));
            }

            var moved = new List<ZyNote>();
            foreach (var n in notes.OrderBy(n => n.Channel).ThenBy(n => n.AbsoluteStartTime))
            {
                int pitch = PitchLetterKeys.PitchForLetter(letter, LettersAt(n, measures), n.MidiNoteNum);
                n.IsSpellingManual = false;   // the letter pressed is the spelling now
                if (n.MidiNoteNum != pitch) n.MidiNoteNum = pitch;
                else NotePitchSpeller.SpellWhereItStands(n);
                n.AlteredByUser = true;   // D141
                PropagatePitchToTiedNotes(n, pitch);
                moved.Add(n);
            }

            AnnouncePitchChanges(moved, measures);
            SelectAfterPitchKey(moved.Cast<ChannelEvent>().Concat(kept).ToList());
            if (moved.Count > 0) PreviewNotesTimed(moved);
            Say(moved.Count == 1 ? $"Pitch {name}." : $"Pitch {name} on {moved.Count} notes.");
            if (moved.Count > 0) edit?.Commit();
            else edit?.Abandon();
            return moved.Count;
        }

        /// <summary>
        /// D555: an accidental key (<paramref name="semitones"/> −2 double flat … +2 double
        /// sharp). Every selected note is written as its own letter, in its own octave, with
        /// that accidental, kept by hand (a flat on D makes D flat; a natural on F sharp makes
        /// F natural); a note tied to it takes the same. Rests, artifacts and chords are left.
        /// One undo step. Returns how many notes were written.
        /// <para>D555 fourth amendment: when the note is selected alone
        /// (<paramref name="selectedAlone"/>: nothing else selected in any lane) and the key
        /// pressed is the one lit for it, the press turns that accidental off
        /// (<see cref="AccidentalAfterTurningOff"/>): the lit flat on a B in B flat major
        /// leaves B natural. A group keeps the plain rule, as no key is lit for it.</para>
        /// </summary>
        internal int ApplyAccidental(int semitones, bool selectedAlone = true)
        {
            var notes = _selectedEvents.OfType<ZyNote>().Distinct(ReferenceEqualityComparer.Instance)
                .Cast<ZyNote>().OrderBy(n => n.Channel).ThenBy(n => n.AbsoluteStartTime).ToList();
            var measures = GetMeasuresList();
            if (notes.Count == 0 || measures == null) return 0;

            string sign = PitchLetterKeys.AccidentalName(semitones);
            bool turnedOff = false;
            if (selectedAlone && notes.Count == 1 && _selectedEvents.All(e => ReferenceEquals(e, notes[0]))
                && WrittenNameOf(notes[0]) is { Accidental: int lit } && lit == semitones)
            {
                semitones = AccidentalAfterTurningOff(notes[0], lit, measures);
                turnedOff = true;
            }
            var edit = BeginEdit(turnedOff ? $"Take off a {sign}"
                : notes.Count == 1 ? $"Write a {sign}" : $"Write a {sign} on {notes.Count} notes",
                notes.Select(n => n.Channel).Distinct());

            var written = new List<ZyNote>();
            foreach (var n in notes)
            {
                if (!PitchLetterKeys.TrySetAccidental(n, semitones, LettersAt(n, measures))) continue;
                n.AlteredByUser = true;   // D141
                PropagatePitchToTiedNotes(n, n.MidiNoteNum);
                foreach (var partner in NoteTies.Chain(n, NoteTies.OrderedNotesOnChannel(measures, n.Channel)))
                    PitchLetterKeys.CopySpelling(n, partner);
                written.Add(n);
            }

            AnnouncePitchChanges(written, measures);
            SelectAfterPitchKey(_selectedEvents.ToList());
            if (written.Count > 0) PreviewNotesTimed(written);
            Say(written.Count == 0 ? (turnedOff ? $"Not done: the {sign} cannot be taken off." : $"Not done: no selected note can take a {sign}.")
                : turnedOff ? $"The {sign} taken off."
                : written.Count == 1 ? $"Written with a {sign}." : $"{written.Count} notes written with a {sign}.");
            if (written.Count > 0) edit?.Commit();
            else edit?.Abandon();
            return written.Count;
        }

        /// <summary>Makes <paramref name="events"/> the lane's selection, as a box drawn round them would.</summary>
        internal void SelectEvents(IEnumerable<ChannelEvent> events) => SelectAfterPitchKey(events.ToList());

        /// <summary>The selection after a pitch key: <paramref name="selection"/>, redrawn, the open Event Data window following.</summary>
        private void SelectAfterPitchKey(IReadOnlyList<ChannelEvent> selection)
        {
            ExitChordEdit();   // D381
            SetSelectedChordTone(null);
            _selectedRects.Clear();
            _selectedEvents.Clear();
            foreach (var e in selection) _selectedEvents.Add(e);

            var vm = GetPianoRollViewModel();
            var only = selection.Count == 1 ? selection[0] : null;
            if (vm != null)
            {
                vm.SelectedNote = only as ZyNote;
                vm.SelectedChord = only as ZyChord;
                vm.SelectedRest = only;   // D433: kept only when it is a rest or an artifact
                if (vm.Composition != null && only != null)
                    vm.Composition.CurrentSelection = only;
            }
            RenderContent();
            if (only != null) UpdateModelessEventDialog(only);
            CommandManager.InvalidateRequerySuggested();   // D350: the keypad re-asks its keys
        }

        /// <summary>
        /// His report 2026-11-28 (row 0pr82): "The notation window does not track the piano roll
        /// or the keypad when it comes to accidentals". A pitch or a spelling changed in place
        /// adds and removes nothing, so no bar announced it and the Notation, which redraws on
        /// a bar's announcement, kept the old drawing. Each bar holding a changed note, or a
        /// note tied to one, now announces the change.
        /// </summary>
        internal static void AnnouncePitchChanges(IEnumerable<ZyNote> notes, IReadOnlyList<Measure>? measures)
        {
            var bars = new HashSet<ChannelBar>(ReferenceEqualityComparer.Instance);
            foreach (var n in notes)
            {
                if ((n.OwningBar ?? n.OwningChord?.OwningBar) is { } bar) bars.Add(bar);
                if (measures == null) continue;
                foreach (var partner in NoteTies.Chain(n, NoteTies.OrderedNotesOnChannel(measures, n.Channel)))
                    if (partner.OwningBar is { } partnerBar) bars.Add(partnerBar);
            }
            foreach (var bar in bars) bar.AnnounceEventChangedInPlace();
        }

        private void Say(string text)
        {
            var vm = GetPianoRollViewModel();
            if (vm != null) vm.StatusText = text;
            try { TraceLogger.LogInspectorEvent("Keypad", text); } catch { }
        }

        // ── D539 first amendment: Shift+Up / Shift+Down move the selection between channels ──

        /// <summary>
        /// The event on <paramref name="channel"/> (a note, a chord, a rest or an artifact)
        /// whose start is nearest <paramref name="anchor"/>; of two as near, the earlier. Null
        /// when this lane does not draw the channel or the channel holds none.
        /// </summary>
        internal ChannelEvent? NearestEventOnChannel(int channel, ulong anchor)
        {
            if (ChannelIndices == null || !ChannelIndices.Contains(channel)) return null;
            ChannelEvent? best = null;
            ulong bestDistance = ulong.MaxValue;
            foreach (var e in GetAllVisibleEventsSorted())
            {
                if (e.Channel != channel || EventKindChange.KindOf(e) == null) continue;
                ulong d = e.AbsoluteStartTime > anchor ? e.AbsoluteStartTime - anchor : anchor - e.AbsoluteStartTime;
                if (d < bestDistance) { best = e; bestDistance = d; }
            }
            return best;
        }

        /// <summary>
        /// Selects <paramref name="target"/> as the Left and Right arrows do: the cursor moves to
        /// its start and a note sounds for a quarter note (not one tied from the note before);
        /// with <paramref name="takeKeyboard"/> the keyboard comes to this lane, so the next
        /// arrow is read here (not when the press came from the Notation, which keeps it).
        /// </summary>
        internal bool SelectByChannelStep(ChannelEvent target, bool takeKeyboard = true)
        {
            if (ChannelIndices == null || !ChannelIndices.Contains(target.Channel)) return false;
            SetSelectionAndRender(target);
            StopTimedPreview();
            GetPianoRollView()?.SeekToTicks(target.AbsoluteStartTime, silenceNotes: false);
            if (target is ZyNote note && !note.TiedLeft)
                PreviewNoteAudition(note);
            if (takeKeyboard) Keyboard.Focus(this);
            return true;
        }
    }
}
