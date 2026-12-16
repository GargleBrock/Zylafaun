using System;
using System.Text.Json;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services
{
    /// <summary>
    /// What the Motivic Row Studio's undo takes back and puts again (his order 2026-11-01,
    /// D423): the working division as the tab would save it — the spans lane, every span
    /// with its parts and its 12 Tone Composition Set, the spans staff's spans — with the
    /// selected set and the span holding it, which the division does not save.
    /// </summary>
    public sealed class MotivicRowLaneState
    {
        public MotivicRowDivision Division { get; set; } = new();

        /// <summary>The selected 12 Tone Composition Set's label, empty when none is.</summary>
        public string SelectedComposition { get; set; } = "";

        /// <summary>The lane position of the span holding the selected set, or -1.</summary>
        public int HoldingSpanIndex { get; set; } = -1;
    }

    /// <summary>
    /// The spans lane's steps on the Motivic Row Studio's own undo history (his order
    /// 2026-11-01, D423), in the shape D199 settled for the sketch: whole-state snapshots,
    /// not hand-written inverses. The history itself is an <see cref="UndoRedoManager"/>
    /// of the tab's own, which the rhythm staff's edits go onto too (D423 second
    /// amendment), so the tab has ONE order of edits and none of them touches the
    /// application's shared stack. The own history is the STAGE before the Row Studio is
    /// bound to a composition (D423 first amendment): once bound, the steps go onto that
    /// composition's history, and the snapshots here carry over.
    ///
    /// <para>The tab hands every state it saves to <see cref="Record"/>; a state that differs
    /// from the one standing in what it EDITS — the spans, the identification letter count,
    /// the spans staff's spans — is one step. Selecting a span, a motif or a set changes
    /// nothing recorded, so it is no step: navigation is not an undoable act (D199). A state
    /// set without a step — the tab first loaded, a row picked, an undo applied — is given
    /// to <see cref="Rebase"/>. A step can carry a further change made in the same gesture
    /// outside the lane — the rhythm staff's bars exchanged — taken back and put again with
    /// it.</para>
    ///
    /// <para>States are kept as their serialized text, so a state handed back can share no
    /// object with the lane on screen. Kept out of the view so a caller with no window can
    /// record and step back (D78): the caller supplies the history and what puts a state
    /// back.</para>
    /// </summary>
    public sealed class MotivicRowLaneHistory
    {
        private readonly UndoRedoManager _history;
        private readonly Action<MotivicRowLaneState> _apply;
        private string? _standing;
        private string? _standingReading;

        /// <param name="history">The undo history the steps go onto.</param>
        /// <param name="apply">Puts a state back on the lane.</param>
        public MotivicRowLaneHistory(UndoRedoManager history, Action<MotivicRowLaneState> apply)
        {
            _history = history ?? throw new ArgumentNullException(nameof(history));
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        /// <summary>
        /// Takes in the state now standing. Returns true when a step was pushed with
        /// <paramref name="description"/>: the state edits something the standing one did
        /// not, or the gesture carried a further change (<paramref name="alsoUndo"/> and
        /// <paramref name="alsoRedo"/>, both given). Returns false when only the selection
        /// moved, or when no state stood before (the first becomes the standing one).
        /// </summary>
        public bool Record(MotivicRowLaneState state, string description, Action? alsoUndo = null, Action? alsoRedo = null)
        {
            string after = Serialize(state);
            string reading = EditReading(state.Division);
            string? before = _standing;
            bool laneChanged = before != null && reading != _standingReading;
            bool carriesMore = alsoUndo != null && alsoRedo != null;

            _standing = after;
            _standingReading = reading;
            if (!laneChanged && !carriesMore) return false;

            _history.Push(description,
                undo: () =>
                {
                    if (laneChanged) Stand(before!);
                    alsoUndo?.Invoke();
                    TraceLogger.LogInspectorEvent("EditHistory", $"Motivic Row Studio: undone — {description}.");
                },
                redo: () =>
                {
                    if (laneChanged) Stand(after);
                    alsoRedo?.Invoke();
                    TraceLogger.LogInspectorEvent("EditHistory", $"Motivic Row Studio: redone — {description}.");
                });
            return true;
        }

        /// <summary>Makes <paramref name="state"/> the standing one without a step.</summary>
        public void Rebase(MotivicRowLaneState state)
        {
            _standing = Serialize(state);
            _standingReading = EditReading(state.Division);
        }

        /// <summary>The part of a division a step changes: the spans, the next
        /// identification letter, the spans staff's spans. The selection is left out.</summary>
        public static string EditReading(MotivicRowDivision division)
            => JsonSerializer.Serialize(new
            {
                division.Spans,
                division.NextSpanLetter,
                division.SpanStaffMarkers,
            });

        private void Stand(string text)
        {
            var state = JsonSerializer.Deserialize<MotivicRowLaneState>(text) ?? new MotivicRowLaneState();
            _standing = text;
            _standingReading = EditReading(state.Division);
            _apply(state);
        }

        private static string Serialize(MotivicRowLaneState state) => JsonSerializer.Serialize(state);
    }
}
