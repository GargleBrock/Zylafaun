using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using AtNoteBounds = AlphaTab.Rendering.Utils.NoteBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// D562 first amendment (his "yes, build 7b and 9b as you describe them here", 2026-12-01):
    /// <list type="bullet">
    /// <item>7b — a double-click on one notehead of a chord selects that one note of the chord,
    /// as in the piano roll (D460 first amendment); dragged up or down it moves by lines and
    /// spaces in the chord's key or mode, the chord's other notes staying where they are; it
    /// never moves in time. A press on the note already selected drags it again (D178). One
    /// undo step. A drop on a pitch another note of the chord already has is refused: the note
    /// goes back.</item>
    /// <item>9b — with a rest and the note right after it on one voice selected together, a
    /// plain click on the note makes them one note (D548), by the roll's own fuse.</item>
    /// </list>
    /// </summary>
    public partial class NotationView
    {
        // A chord tone being dragged up or down.
        private ToneDrag? _toneDrag;

        private sealed class ToneDrag
        {
            public ToneDrag(ZyChord chord, ZyNote tone, NotationPitchDrag drag)
            {
                Chord = chord;
                Tone = tone;
                Drag = drag;
                OriginalManualSpelling = tone.IsSpellingManual;
            }

            public ZyChord Chord { get; }
            public ZyNote Tone { get; }
            public NotationPitchDrag Drag { get; }
            public bool OriginalManualSpelling { get; }
            public StaffLetterMap? Letters { get; set; }
            public UndoableEdit? Edit { get; set; }
        }

        /// <summary>True when anything is selected: an event, or one note of a chord by itself.</summary>
        private bool HasAnySelection() => CurrentSelection().Count > 0 || _vm?.SelectedChordTone != null;

        /// <summary>The note of a chord whose drawn head is under the point, with the head's bounds; null elsewhere.</summary>
        private (ZyChord Chord, ZyNote Tone, AtNoteBounds Bounds)? ChordToneAt(Point at)
        {
            if (_map == null || NoteheadAt(at) is not { } hit || hit.Event is not ZyChord chord) return null;
            if (!_map.SourceOf.TryGetValue(hit.Bounds.Note, out var drawn)) return null;
            var tone = chord.Notes.FirstOrDefault(t => t.MidiNoteNum == drawn.MidiNoteNum);
            return tone == null ? null : (chord, tone, hit.Bounds);
        }

        /// <summary>The selected chord note when the point is on its drawn head; null otherwise.</summary>
        private (ZyChord Chord, ZyNote Tone, AtNoteBounds Bounds)? SelectedChordToneAt(Point at)
        {
            if (_vm?.SelectedChordTone is not { } selected || ChordToneAt(at) is not { } hit) return null;
            return ReferenceEquals(hit.Chord, selected.Chord) && ReferenceEquals(hit.Tone, selected.Tone) ? hit : null;
        }

        /// <summary>
        /// A double-click on a chord's notehead: that note of the chord is selected by itself, in
        /// the piano roll too, and its drag up or down is armed. True when taken.
        /// </summary>
        private bool SelectChordToneAt(Point at)
        {
            if (ChordToneAt(at) is not { } hit || Roll() is not { } roll) return false;
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            bool selected = false;
            try { selected = roll.SelectChordToneFromAnotherSurface(hit.Chord, hit.Tone); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Selecting the chord's note failed: " + ex.Message); }
            if (!selected) return true;
            QueueSelectionUpdate();
            BeginToneDrag(hit, at);
            TraceLogger.LogInspectorEvent("Notation",
                $"Double-click: {hit.Tone.GetNoteName()} of the chord in bar {hit.Chord.MeasureNumber}, channel {hit.Chord.Channel}, selected by itself; drag it up or down.");
            return true;
        }

        /// <summary>A press on the chord note selected by itself drags it again (D178). True when armed.</summary>
        internal bool BeginSelectedToneDragAt(Point at)
        {
            if (SelectedChordToneAt(at) is not { } hit) return false;
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            BeginToneDrag(hit, at);
            return true;
        }

        private void BeginToneDrag((ZyChord Chord, ZyNote Tone, AtNoteBounds Bounds) hit, Point at)
        {
            double staffHeight = 0;
            try { staffHeight = hit.Bounds.BeatBounds?.BarBounds?.VisualBounds?.H ?? 0; }
            catch { /* bounds without a staff: the notehead's height stands in */ }
            _toneDrag = new ToneDrag(hit.Chord, hit.Tone,
                new NotationPitchDrag(hit.Tone, at.Y, NotationPitchDrag.StepPixelsFrom(staffHeight, hit.Bounds.NoteHeadBounds.H)));
            NotationHost.CaptureMouse();
        }

        /// <summary>
        /// The pointer at <paramref name="y"/>: when the step count changes, the chord's note takes
        /// the pitch that many lines and spaces from where it stood, in the chord's key or mode,
        /// and the score is drawn again. A step past MIDI 0 or 127 is not taken.
        /// </summary>
        internal void MoveToneDragTo(double y)
        {
            var td = _toneDrag;
            if (td == null || !td.Drag.Update(y)) return;
            var measures = EditableMeasures();
            if (measures == null) return;
            var chord = td.Chord;
            if (td.Edit == null)
            {
                // The first step makes the gesture an edit, on the one undo history (D390 first amendment).
                td.Letters = LettersAt(chord.Channel, chord.MeasureNumber, chord.AbsoluteStartTime - chord.StartTime, chord.StartTime);
                td.Edit = UndoableEdit.Begin("Change chord tone pitch (notation)", EditDocument(), measures,
                    new[] { chord.Channel }, AfterPitchRestore);
                NotationHost.Cursor = Cursors.SizeNS;
            }
            var letters = td.Letters ?? StaffLetterMap.CMajor;
            int steps = td.Drag.Steps;
            int target = steps == 0 ? td.Drag.OriginalMidi : letters.Step(td.Drag.OriginalMidi, td.Drag.OriginalSpelling, steps);
            if (target < 0 || target > 127) return;
            td.Tone.MidiNoteNum = target;
            td.Tone.Accidental = steps == 0
                ? td.Drag.OriginalSpelling
                : letters.Place(target, Accidental.Natural).Offset > 0 ? Accidental.Sharp : Accidental.Natural;
            td.Tone.IsSpellingManual = steps == 0 && td.OriginalManualSpelling;
            _rebuildDebounce.Stop();
            RebuildContent();
        }

        /// <summary>
        /// The drag of a chord's note ends: on a new pitch, the roll's own follow-up (ties, the
        /// chord's tied segments, Edit Chord) and one undo step; on a pitch another note of the
        /// chord holds, or back where it began, the note goes back and nothing is recorded. The
        /// note stays selected.
        /// </summary>
        internal void EndToneDrag()
        {
            var td = _toneDrag;
            if (td == null) return;
            _toneDrag = null;
            NotationHost.Cursor = null;
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
            if (td.Edit == null) return;

            var tone = td.Tone;
            int original = td.Drag.OriginalMidi;
            int final = tone.MidiNoteNum;
            var clash = td.Chord.Notes.FirstOrDefault(o => !ReferenceEquals(o, tone) && o.MidiNoteNum == final);
            if (final == original || clash != null)
            {
                tone.MidiNoteNum = original;
                tone.Accidental = td.Drag.OriginalSpelling;
                tone.IsSpellingManual = td.OriginalManualSpelling;
                td.Edit.Commit();   // nothing changed, so nothing is recorded
                _rebuildDebounce.Stop();
                RebuildContent();
                if (clash != null)
                {
                    string said = $"The chord already holds {clash.GetNoteName()} — the note went back.";
                    if (_vm != null) _vm.StatusText = said;
                    TraceLogger.LogInspectorEvent("Notation", said);
                }
                return;
            }

            tone.AlteredByUser = true;   // D141
            try { Roll()?.FinishChordToneMoveFromAnotherSurface(td.Chord, tone, original); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "The piano roll's follow-up to the chord note's move failed: " + ex.Message); }
            td.Edit.Commit();
            _rebuildDebounce.Stop();
            RebuildContent();
            QueueSelectionUpdate();
            if (_vm != null) _vm.StatusText = $"Chord note moved to {tone.GetNoteName()}.";
            TraceLogger.LogInspectorEvent("Notation",
                $"Chord note MIDI {original} → {final}, bar {td.Chord.MeasureNumber}, channel {td.Chord.Channel} " +
                $"[{string.Join(" ", td.Chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p))}].");
        }

        /// <summary>
        /// 9b: a plain click on the note of a selected rest-and-note pair (the rest right before
        /// the note, on one voice): the roll's fuse makes them one note (D548). True when fused.
        /// </summary>
        private bool FuseRestIntoNoteFromHere(ZyNote note)
        {
            bool fused = false;
            try { fused = Roll()?.FuseRestIntoNoteFromAnotherSurface(note) == true; }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Fusing the rest into the note failed: " + ex.Message); }
            if (!fused) return false;
            _rebuildDebounce.Stop();
            RebuildContent();
            QueueSelectionUpdate();
            TraceLogger.LogInspectorEvent("Notation",
                $"Click on the note of a selected rest and note: the two are one note now, bar {note.MeasureNumber}, channel {note.Channel}.");
            return true;
        }
    }
}
