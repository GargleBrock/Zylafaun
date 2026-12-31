using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One editing gesture on NOTES' OWN VALUES — their velocity, their aftertouch points
    /// and those points' spans' kinds, their altered-by-user mark — recorded so it can be
    /// undone and redone (D378 first amendment, his report 2026-10-18: undo "does not work
    /// at all in the velocity lane"). One note, or the notes of a group selected in the
    /// velocity lane (D379 second amendment): the gesture is one step either way.
    ///
    /// <para>The same begin-and-commit shape as <see cref="UndoableEdit"/> for the note
    /// lanes and <see cref="CurveUndoableEdit"/> for the function lanes: Begin captures
    /// the notes' values, Commit captures them again and pushes onto
    /// <see cref="UndoRedoManager"/> only when the two differ. But the state is written
    /// back INTO THE SAME NOTE OBJECT: nothing is replaced, so the note lane's
    /// rectangles, the Event Data dialog and the velocity lane's own references all
    /// still name the note, and the note's property-change notices tell the velocity
    /// lane to redraw. The edit belongs to the composition or the asset workspace it
    /// was made in, as every other edit does, so all three kinds share one history.</para>
    /// </summary>
    public sealed class NoteValueUndoableEdit
    {
        private readonly string _description;
        private readonly object _document;
        private readonly IReadOnlyList<ChannelEvent> _notes;
        private readonly IReadOnlyList<NoteValueSnapshot> _before;
        private readonly Action _afterRestore;
        private bool _finished;

        private NoteValueUndoableEdit(string description, object document, IReadOnlyList<ChannelEvent> notes,
            IReadOnlyList<NoteValueSnapshot> before, Action afterRestore)
        {
            _description = description;
            _document = document;
            _notes = notes;
            _before = before;
            _afterRestore = afterRestore;
        }

        /// <summary>
        /// Captures the note's values before the gesture. Returns null when there is
        /// nothing to record against — no document, or an event that is not a note of
        /// either kind — and every call on a null edit is then a no-op.
        /// </summary>
        public static NoteValueUndoableEdit? Begin(string description, object? document, ChannelEvent? note, Action afterRestore)
            => Begin(description, document, note == null ? Array.Empty<ChannelEvent>() : new[] { note }, afterRestore);

        /// <summary>The same for several notes changed by one gesture: one step for all of them.</summary>
        public static NoteValueUndoableEdit? Begin(string description, object? document, IEnumerable<ChannelEvent> notes, Action afterRestore)
        {
            var held = notes.Where(n => n is ZyNote or ZyAMNote).Distinct().ToList();
            if (document == null || held.Count == 0) return null;
            try
            {
                EditHistory.EnterDocument(document);
                return new NoteValueUndoableEdit(description, document, held, Capture(held), afterRestore);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the note before it failed ({ex.GetType().Name}).");
                return null;
            }
        }

        /// <summary>Records the gesture. Does nothing if the values are unchanged, or if this edit is already finished.</summary>
        public void Commit()
        {
            if (_finished) return;
            _finished = true;
            try
            {
                var after = Capture(_notes);
                if (after.Select(s => s.Reading).SequenceEqual(_before.Select(s => s.Reading))) return;

                var description = _description;
                var document = _document;
                var notes = _notes;
                var before = _before;
                var afterRestore = _afterRestore;

                UndoRedoManager.Instance.Push(description,
                    undo: () => Apply(before, notes, document, afterRestore, "Undone", description),
                    redo: () => Apply(after, notes, document, afterRestore, "Redone", description));
                (document as Zylafaun.Models.Composition)?.NoteValueChangedInPlace();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was not recorded for undo ({ex.GetType().Name}).");
            }
        }

        /// <summary>Drops the gesture without recording it.</summary>
        public void Abandon() => _finished = true;

        private static List<NoteValueSnapshot> Capture(IEnumerable<ChannelEvent> notes) => notes.Select(NoteValueSnapshot.Capture).ToList();

        private static void Apply(IReadOnlyList<NoteValueSnapshot> snapshots, IReadOnlyList<ChannelEvent> notes, object document,
            Action afterRestore, string verb, string description)
        {
            if (!EditHistory.IsCurrentDocument(document))
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }
            try
            {
                for (int i = 0; i < notes.Count; i++) snapshots[i].RestoreInto(notes[i]);
                (document as Zylafaun.Models.Composition)?.NoteValueChangedInPlace();
                afterRestore();
                TraceLogger.LogInspectorEvent("EditHistory", $"{verb}: {description}.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' could not be {verb.ToLowerInvariant()} ({ex.GetType().Name}).");
            }
        }
    }

    /// <summary>
    /// A note's own editable values at one moment: velocity, the altered-by-user mark
    /// (D141), and for a metric note its aftertouch points and span kinds (D104).
    /// </summary>
    public sealed class NoteValueSnapshot
    {
        public int Velocity { get; }
        public bool AlteredByUser { get; }
        public IReadOnlyList<NoteAftertouchAnchor> AftertouchAnchors { get; }
        public IReadOnlyList<AftertouchSegmentKind> AftertouchSegmentKinds { get; }

        /// <summary>One line naming every value held; two snapshots with equal readings hold the same values.</summary>
        public string Reading { get; }

        private NoteValueSnapshot(int velocity, bool alteredByUser,
            IReadOnlyList<NoteAftertouchAnchor> anchors, IReadOnlyList<AftertouchSegmentKind> kinds)
        {
            Velocity = velocity;
            AlteredByUser = alteredByUser;
            AftertouchAnchors = anchors;
            AftertouchSegmentKinds = kinds;
            var sb = new StringBuilder();
            sb.Append(velocity).Append('|').Append(alteredByUser ? '1' : '0').Append('|');
            foreach (var a in anchors) sb.Append(a.OffsetChronons).Append('/').Append(a.Value).Append(' ');
            sb.Append('|');
            foreach (var k in kinds) sb.Append((int)k).Append(' ');
            Reading = sb.ToString();
        }

        public static NoteValueSnapshot Capture(ChannelEvent note) => note switch
        {
            ZyNote n => new NoteValueSnapshot(n.Velocity, n.AlteredByUser,
                n.AftertouchAnchors.ToList(), n.GetAftertouchSegmentKinds().ToList()),
            ZyAMNote a => new NoteValueSnapshot(a.Velocity, a.AlteredByUser,
                Array.Empty<NoteAftertouchAnchor>(), Array.Empty<AftertouchSegmentKind>()),
            _ => throw new ArgumentException("Only a note of either kind has values to capture.", nameof(note))
        };

        /// <summary>Writes these values back into <paramref name="note"/>, the same object, in place.</summary>
        public void RestoreInto(ChannelEvent note)
        {
            switch (note)
            {
                case ZyNote n:
                    n.Velocity = Velocity;
                    n.RestoreAftertouch(AftertouchAnchors, AftertouchSegmentKinds);
                    n.AlteredByUser = AlteredByUser;
                    break;
                case ZyAMNote a:
                    a.Velocity = Velocity;
                    a.AlteredByUser = AlteredByUser;
                    break;
            }
        }
    }
}
