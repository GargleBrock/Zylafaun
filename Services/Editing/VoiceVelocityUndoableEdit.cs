using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One stay on screen of a slider that changes the velocities of a whole voice — the
    /// range-scale slider (D520 second amendment) or the slider that moves every note of the
    /// voice together (D284) — recorded so it can be undone and redone (D520 third amendment,
    /// his word 2026-11-16).
    ///
    /// <para>The same begin-and-commit shape as <see cref="NoteValueUndoableEdit"/>, over many
    /// notes at once: Begin captures every note's velocity, set velocity and altered-by-user
    /// mark, and the voice's range scale when the voice has a channel record; Commit captures
    /// them again and pushes onto <see cref="UndoRedoManager"/> only when the two differ. The
    /// values are written back into the same note objects.</para>
    /// </summary>
    public sealed class VoiceVelocityUndoableEdit
    {
        private readonly string _description;
        private readonly object _document;
        private readonly IReadOnlyList<ChannelEvent> _notes;
        private readonly ChannelMetadata? _channel;
        private readonly Snapshot _before;
        private readonly Action _afterRestore;
        private bool _finished;

        private VoiceVelocityUndoableEdit(string description, object document, IReadOnlyList<ChannelEvent> notes,
            ChannelMetadata? channel, Snapshot before, Action afterRestore)
        {
            _description = description;
            _document = document;
            _notes = notes;
            _channel = channel;
            _before = before;
            _afterRestore = afterRestore;
        }

        /// <summary>
        /// Captures the voice's notes before the slider moves anything. Null when there is no
        /// document or no note; every call on a null edit is then a no-op.
        /// </summary>
        public static VoiceVelocityUndoableEdit? Begin(string description, object? document,
            IReadOnlyList<ChannelEvent>? notes, ChannelMetadata? channel, Action afterRestore)
        {
            if (document == null || notes == null || notes.Count == 0) return null;
            try
            {
                EditHistory.EnterDocument(document);
                var held = notes.ToList();
                return new VoiceVelocityUndoableEdit(description, document, held, channel,
                    Snapshot.Capture(held, channel), afterRestore);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the voice before it failed ({ex.GetType().Name}).");
                return null;
            }
        }

        /// <summary>Records the gesture. Does nothing if nothing changed, or if this edit is already finished.</summary>
        public void Commit()
        {
            if (_finished) return;
            _finished = true;
            try
            {
                var after = Snapshot.Capture(_notes, _channel);
                if (after.Reading == _before.Reading) return;

                var description = _description;
                var document = _document;
                var notes = _notes;
                var channel = _channel;
                var before = _before;
                var afterRestore = _afterRestore;

                UndoRedoManager.Instance.Push(description,
                    undo: () => Apply(before, notes, channel, document, afterRestore, "Undone", description),
                    redo: () => Apply(after, notes, channel, document, afterRestore, "Redone", description));
                (document as Zylafaun.Models.Composition)?.NoteValueChangedInPlace();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was not recorded for undo ({ex.GetType().Name}).");
            }
        }

        private static void Apply(Snapshot snapshot, IReadOnlyList<ChannelEvent> notes, ChannelMetadata? channel,
            object document, Action afterRestore, string verb, string description)
        {
            if (!EditHistory.IsCurrentDocument(document))
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }
            try
            {
                snapshot.RestoreInto(notes, channel);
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

        /// <summary>The voice's notes' velocity values and the voice's range scale at one moment.</summary>
        private sealed class Snapshot
        {
            private readonly (int Velocity, int? SetVelocity, bool Altered)[] _values;
            private readonly double _rangeScale;
            public string Reading { get; }

            private Snapshot((int, int?, bool)[] values, double rangeScale)
            {
                _values = values;
                _rangeScale = rangeScale;
                var sb = new StringBuilder();
                sb.Append(rangeScale.ToString("R", CultureInfo.InvariantCulture)).Append(';');
                foreach (var (velocity, set, altered) in values)
                    sb.Append(velocity).Append('/').Append(set?.ToString(CultureInfo.InvariantCulture) ?? "-")
                      .Append(altered ? '!' : ' ');
                Reading = sb.ToString();
            }

            public static Snapshot Capture(IReadOnlyList<ChannelEvent> notes, ChannelMetadata? channel)
            {
                var values = new (int, int?, bool)[notes.Count];
                for (int i = 0; i < notes.Count; i++)
                {
                    values[i] = notes[i] switch
                    {
                        ZyNote n => (n.Velocity, n.SetVelocity, n.AlteredByUser),
                        ZyAMNote a => (a.Velocity, a.SetVelocity, a.AlteredByUser),
                        _ => (0, null, false),
                    };
                }
                return new Snapshot(values, VelocityRangeScale.Of(channel));
            }

            public void RestoreInto(IReadOnlyList<ChannelEvent> notes, ChannelMetadata? channel)
            {
                for (int i = 0; i < notes.Count && i < _values.Length; i++)
                {
                    var (velocity, set, altered) = _values[i];
                    switch (notes[i])
                    {
                        case ZyNote n:
                            n.Velocity = velocity; n.SetVelocity = set; n.AlteredByUser = altered;
                            break;
                        case ZyAMNote a:
                            a.Velocity = velocity; a.SetVelocity = set; a.AlteredByUser = altered;
                            break;
                    }
                }
                if (channel != null)
                {
                    if (_rangeScale == 0.0) channel.RemoveParameter(VelocityRangeScale.ParameterKey);
                    else channel.SetParameter(VelocityRangeScale.ParameterKey, _rangeScale);
                }
            }
        }
    }
}
