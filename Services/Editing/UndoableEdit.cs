using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One editing gesture, recorded so it can be undone and redone (ISS-147).
    ///
    /// <para>Use: <see cref="Begin"/> before touching anything, then
    /// <see cref="Commit"/> once the gesture has finished. Commit compares the
    /// state it finds against the state Begin captured and pushes onto
    /// <see cref="UndoRedoManager"/> only if they differ, so a gesture the user
    /// abandoned — or one that turned out to change nothing — leaves no entry
    /// behind. A gesture that is cancelled simply never calls Commit.</para>
    ///
    /// <para>An edit belongs to the document it was made against (the composition
    /// or the asset workspace). Beginning an edit against a different document
    /// clears the history first: entries recorded against a document that is no
    /// longer open would restore into measures nothing is showing.</para>
    /// </summary>
    public sealed class UndoableEdit
    {
        private readonly string _description;
        private readonly object _document;
        private readonly IReadOnlyList<Measure> _measures;
        private readonly int[] _channels;
        private readonly ChannelEditSnapshot _before;
        private readonly string _beforeReading;
        private readonly Action _afterRestore;
        private readonly Func<IReadOnlyList<Measure>>? _readMeasureList;
        private readonly Action<IReadOnlyList<Measure>>? _writeMeasureList;
        private readonly List<Measure>? _beforeMeasureList;
        private bool _finished;

        private UndoableEdit(string description, object document, IReadOnlyList<Measure> measures,
            int[] channels, ChannelEditSnapshot before, Action afterRestore,
            Func<IReadOnlyList<Measure>>? readMeasureList, Action<IReadOnlyList<Measure>>? writeMeasureList)
        {
            _description = description;
            _document = document;
            _measures = measures;
            _channels = channels;
            _before = before;
            _beforeReading = before.Reading();
            _afterRestore = afterRestore;
            _readMeasureList = readMeasureList;
            _writeMeasureList = writeMeasureList;
            _beforeMeasureList = readMeasureList?.Invoke().ToList();
        }

        /// <summary>
        /// Captures the state the gesture is about to change. Returns null when
        /// there is nothing to record against — no document, no measures, no
        /// channels — and every call on a null edit is then a no-op, so callers
        /// need no branching.
        /// <para>Given <paramref name="readMeasureList"/> and <paramref name="writeMeasureList"/>,
        /// the document's LIST of measures is recorded too, and an undo or redo puts it back
        /// when the gesture added bars or removed them (2026-11-04) — before, only the events
        /// were, so the undo of a push past the last bar left the added bars standing with
        /// what had been pushed into them.</para>
        /// </summary>
        public static UndoableEdit? Begin(
            string description,
            object? document,
            IReadOnlyList<Measure>? measures,
            IEnumerable<int>? channels,
            Action afterRestore,
            Func<IReadOnlyList<Measure>>? readMeasureList = null,
            Action<IReadOnlyList<Measure>>? writeMeasureList = null)
        {
            if (document == null || measures == null || measures.Count == 0) return null;
            var wanted = (channels ?? Array.Empty<int>()).Distinct().ToArray();
            if (wanted.Length == 0) return null;

            try
            {
                EditHistory.EnterDocument(document);
                var before = ChannelEditSnapshot.Capture(measures, wanted);
                return new UndoableEdit(description, document, measures, wanted, before, afterRestore,
                    writeMeasureList != null ? readMeasureList : null, readMeasureList != null ? writeMeasureList : null);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the state before it failed ({ex.GetType().Name}).");
                return null;
            }
        }

        /// <summary>
        /// Records the gesture. Does nothing if the state is unchanged, or if
        /// this edit has already been committed or abandoned.
        /// </summary>
        public void Commit()
        {
            if (_finished) return;
            _finished = true;

            try
            {
                var after = ChannelEditSnapshot.Capture(_measures, _channels);
                if (TidyChangedBars != null)
                {
                    try
                    {
                        var changedBars = ChangedBars(after);
                        if (changedBars.Count > 0 && TidyChangedBars(changedBars))
                            after = ChannelEditSnapshot.Capture(_measures, _channels);
                    }
                    catch (Exception ex)
                    {
                        TraceLogger.LogInspectorEvent("EditHistory",
                            $"'{_description}': tidying the bars it changed failed ({ex.GetType().Name}); the edit stands untidied.");
                    }
                }
                var afterMeasureList = _readMeasureList?.Invoke().ToList();
                bool listChanged = _beforeMeasureList != null && afterMeasureList != null
                    && !_beforeMeasureList.SequenceEqual(afterMeasureList);
                if (!listChanged && after.Reading() == _beforeReading) return;

                // Locals: the closures must not hold this edit alive.
                var description = _description;
                var document = _document;
                var measures = _measures;
                var before = _before;
                var afterRestore = _afterRestore;
                var writeList = listChanged ? _writeMeasureList : null;
                var beforeList = _beforeMeasureList;

                UndoRedoManager.Instance.Push(description,
                    undo: () => Apply(before, measures, document, afterRestore, "Undone", description,
                        writeList == null ? null : () => writeList(beforeList!)),
                    redo: () => Apply(after, measures, document, afterRestore, "Redone", description,
                        writeList == null ? null : () => writeList(afterMeasureList!)));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was not recorded for undo ({ex.GetType().Name}).");
            }
        }

        /// <summary>
        /// D497: called by <see cref="Commit"/>, before the state after the gesture is recorded,
        /// with the measures and channels of every bar the gesture changed, so the caller can
        /// tidy those bars (the piano roll merges runs of rests and of artifacts there) within
        /// the same undo step. It returns true when it changed anything. Null: nothing is tidied.
        /// </summary>
        public Func<IReadOnlyList<(Measure Measure, int Channel)>, bool>? TidyChangedBars { get; set; }

        // The bars the gesture changed, as measures and channels, for TidyChangedBars.
        private List<(Measure, int)> ChangedBars(ChannelEditSnapshot after)
        {
            var byNumber = new Dictionary<int, Measure>();
            foreach (var m in _readMeasureList?.Invoke() ?? _measures)
                byNumber[m.MeasureNumber] = m;
            var bars = new List<(Measure, int)>();
            foreach (var (number, channel) in _before.BarsDifferingFrom(after))
                if (byNumber.TryGetValue(number, out var measure)) bars.Add((measure, channel));
            return bars;
        }

        /// <summary>Drops the gesture without recording it. Calling Commit afterwards does nothing.</summary>
        public void Abandon() => _finished = true;

        /// <summary>
        /// Takes the gesture back: whatever it has changed so far is put back as
        /// <see cref="Begin"/> found it, and nothing is recorded (his report 2026-12-07: a
        /// group dragged onto other notes, the Write / Shift Right menu closed without a
        /// choice, stood at its new pitches with nothing for Ctrl+Z to take back). True when
        /// something had been changed and was put back; false when the state already stood
        /// as it began, or this edit was already committed, abandoned or taken back.
        /// </summary>
        public bool Revert()
        {
            if (_finished) return false;
            _finished = true;

            try
            {
                var now = ChannelEditSnapshot.Capture(_measures, _channels);
                var nowList = _readMeasureList?.Invoke().ToList();
                bool listChanged = _beforeMeasureList != null && nowList != null
                    && !_beforeMeasureList.SequenceEqual(nowList);
                if (!listChanged && now.Reading() == _beforeReading) return false;

                // The bars first, so the events are restored into measures the document holds.
                if (listChanged) _writeMeasureList?.Invoke(_beforeMeasureList!);
                _before.RestoreInto(_measures);
                _afterRestore();
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was taken back before it was finished: everything stands as it did.");
                return true;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' could not be taken back ({ex.GetType().Name}).");
                return false;
            }
        }

        private static void Apply(ChannelEditSnapshot snapshot, IReadOnlyList<Measure> measures,
            object document, Action afterRestore, string verb, string description, Action? restoreMeasureList = null)
        {
            if (!EditHistory.IsCurrentDocument(document))
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }

            try
            {
                // Timed and reported: the restore and the redraw are the two halves
                // that can grow with the size of the material, and a number in the
                // log is the only way to tell which one is costing when it does.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                // The bars first, so the events are restored into measures the document holds.
                restoreMeasureList?.Invoke();
                snapshot.RestoreInto(measures);
                long restoreMs = clock.ElapsedMilliseconds;
                afterRestore();
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"{verb}: {description} ({clock.ElapsedMilliseconds} ms — {restoreMs} restoring, " +
                    $"{clock.ElapsedMilliseconds - restoreMs} redrawing).");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' could not be {verb.ToLowerInvariant()} ({ex.GetType().Name}).");
            }
        }
    }

    /// <summary>
    /// Which document the recorded edits belong to. The undo history is one
    /// stack for the whole application, so opening different material has to
    /// empty it — an entry recorded against a composition that is no longer
    /// open would restore into measures nothing is showing.
    /// </summary>
    public static class EditHistory
    {
        private static readonly object Gate = new();
        private static WeakReference<object>? _document;

        /// <summary>
        /// Declares which document is being edited. Clears the history when it
        /// is not the one the previous edits were made against.
        /// </summary>
        public static void EnterDocument(object document)
        {
            lock (Gate)
            {
                if (_document != null && _document.TryGetTarget(out var current)
                    && ReferenceEquals(current, document))
                    return;

                bool hadHistory = UndoRedoManager.Instance.CanUndo || UndoRedoManager.Instance.CanRedo;
                _document = new WeakReference<object>(document);
                if (hadHistory)
                {
                    UndoRedoManager.Instance.Clear();
                    TraceLogger.LogInspectorEvent("EditHistory",
                        "Undo history cleared: the edits recorded belonged to other material.");
                }
            }
        }

        /// <summary>True when <paramref name="document"/> is the one now being edited.</summary>
        public static bool IsCurrentDocument(object document)
        {
            lock (Gate)
            {
                return _document != null
                    && _document.TryGetTarget(out var current)
                    && ReferenceEquals(current, document);
            }
        }

        /// <summary>
        /// Sets the history of the open document aside while a window over the program edits a small piece of its own (ruling
        /// C204, thirty-fourth amendment: the Figure window), which begins with no history. Disposed, as that window closes, it
        /// puts the open document and its history back as they were; what was recorded in between is gone.
        /// </summary>
        public static IDisposable SetAside()
        {
            lock (Gate)
            {
                var document = _document;
                var putBack = UndoRedoManager.Instance.SetAside();
                _document = null;
                return new Aside(() =>
                {
                    lock (Gate)
                    {
                        putBack();
                        _document = document;
                    }
                });
            }
        }

        private sealed class Aside : IDisposable
        {
            private Action? _putBack;
            public Aside(Action putBack) => _putBack = putBack;
            public void Dispose() { _putBack?.Invoke(); _putBack = null; }
        }

        /// <summary>Forgets the current document and empties the history.</summary>
        public static void Reset()
        {
            lock (Gate)
            {
                _document = null;
                UndoRedoManager.Instance.Clear();
            }
        }
    }
}
