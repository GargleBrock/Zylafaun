using System.Text;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// A copy of everything standing on a set of channels, across every measure —
    /// the state an editing gesture can be returned to (ISS-147).
    ///
    /// <para>Whole-state capture, not per-gesture inverse logic. An editing gesture
    /// on this surface rarely changes only the thing grabbed: shortening a note
    /// fills the vacated span with artifacts (D107), a drop onto an occupied spot
    /// writes over or shifts its neighbours, a stretch past a bar line rebuilds
    /// tied segments, a delete leaves an artifact behind. Hand-written inverses
    /// would have to reproduce every one of those consequences and would rot as
    /// the gestures grow. Capturing the channels before and after costs some
    /// copying and gets all of it for nothing. The same shape already serves the
    /// Event Data dialog's Revert, which restores structural side effects the
    /// same way.</para>
    ///
    /// <para>Events are cloned on the way in AND on the way out, so one snapshot
    /// can be restored any number of times — an undo, a redo, an undo again. The
    /// clone keeps the original <see cref="ChannelEvent.EventId"/>, so an event
    /// keeps its durable identity across a restore even though the object is a
    /// different one.</para>
    /// </summary>
    public sealed class ChannelEditSnapshot
    {
        private readonly Dictionary<(int Measure, int Channel), List<ChannelEvent>> _byBar = new();
        private readonly int[] _channels;

        /// <summary>
        /// Where each event carried by REFERENCE (one that cannot clone itself — the annotation
        /// channel's markers) stood at the capture. The object is the live one, so a later move
        /// changes it; without this a restore put the marker back into its old bar still holding
        /// its new offset, and an undo of a Resize all left the markers wrong (2026-11-24).
        /// </summary>
        private readonly Dictionary<ChannelEvent, Placement> _placedByReference = new(ReferenceEqualityComparer.Instance);

        private readonly record struct Placement(ulong StartTime, ulong AbsoluteStartTime, int MeasureNumber, ulong? MetricChronons);

        /// <summary>The channels this snapshot covers.</summary>
        public IReadOnlyList<int> Channels => _channels;

        private ChannelEditSnapshot(int[] channels) => _channels = channels;

        /// <summary>A copy of <paramref name="evt"/>; one carried by reference is first put back
        /// where it stood at the capture.</summary>
        private ChannelEvent Restored(ChannelEvent evt)
        {
            var copy = CopyOf(evt);
            if (ReferenceEquals(copy, evt) && _placedByReference.TryGetValue(evt, out var p))
            {
                evt.StartTime = p.StartTime;
                evt.AbsoluteStartTime = p.AbsoluteStartTime;
                evt.MeasureNumber = p.MeasureNumber;
                evt.MetricChronons = p.MetricChronons;
            }
            return copy;
        }

        /// <summary>
        /// Copies every event standing on <paramref name="channels"/> in every
        /// measure of <paramref name="measures"/>.
        /// </summary>
        public static ChannelEditSnapshot Capture(IReadOnlyList<Measure> measures, IEnumerable<int> channels)
        {
            var wanted = channels.Distinct().ToArray();
            var snapshot = new ChannelEditSnapshot(wanted);
            foreach (var measure in measures)
            {
                foreach (int channel in wanted)
                {
                    var bar = measure.GetChannelBar(channel);
                    if (bar == null) continue;
                    var copies = new List<ChannelEvent>(bar.Events.Count);
                    foreach (var evt in bar.Events)
                    {
                        var copy = CopyOf(evt);
                        if (ReferenceEquals(copy, evt))
                            snapshot._placedByReference[evt] = new Placement(
                                evt.StartTime, evt.AbsoluteStartTime, evt.MeasureNumber, evt.MetricChronons);
                        copies.Add(copy);
                    }
                    snapshot._byBar[(measure.MeasureNumber, channel)] = copies;
                }
            }
            return snapshot;
        }

        /// <summary>
        /// Puts the captured state back. Every covered bar is emptied and refilled
        /// from the copies, so events the gesture ADDED disappear and events it
        /// removed come back.
        ///
        /// <para>The whole refill runs inside each bar's
        /// <see cref="ChannelBar.DeferEventsChanged"/> scope, so a bar announces
        /// its change ONCE at the end instead of once per event. That is not a
        /// nicety: emptying and refilling a bar of a hundred events announced a
        /// hundred and one changes, and the Velocity / Aftertouch lane answers
        /// every announcement by re-subscribing across every measure and channel
        /// and redrawing itself. Undoing a gesture therefore took about a third
        /// of a second (his report, 2026-08-11); deferring collapses it to one
        /// pass per bar.</para>
        /// </summary>
        public void RestoreInto(IReadOnlyList<Measure> measures)
        {
            var deferrals = new List<IDisposable>();
            try
            {
                // Every covered bar is emptied BEFORE any is refilled (2026-11-24): emptying a
                // bar detaches its events, and an event carried by reference that the gesture
                // had moved into a later bar was put back into its own bar first and then
                // detached again when the later bar was emptied.
                var bars = new List<(ChannelBar Bar, int Measure, int Channel)>();
                foreach (var measure in measures)
                {
                    foreach (int channel in _channels)
                    {
                        var bar = measure.GetChannelBar(channel);
                        if (bar == null) continue;
                        deferrals.Add(bar.DeferEventsChanged());
                        bar.ClearEvents();
                        bars.Add((bar, measure.MeasureNumber, channel));
                    }
                }
                foreach (var (bar, measureNumber, channel) in bars)
                {
                    if (!_byBar.TryGetValue((measureNumber, channel), out var stored)) continue;
                    foreach (var evt in stored)
                        bar.AddEventDirect(Restored(evt));
                }
            }
            finally
            {
                // Held open until every bar is refilled, so nothing listening sees
                // the material half-restored.
                foreach (var deferral in deferrals) deferral.Dispose();
            }
        }

        /// <summary>
        /// A short reading of the captured state over every field an editing
        /// gesture on this surface can change. Two snapshots reading alike stand
        /// for the same state, which is how a gesture that changed nothing is
        /// told from one that did and kept off the undo stack.
        /// </summary>
        public string Reading()
        {
            var sb = new StringBuilder();
            foreach (var key in _byBar.Keys.OrderBy(k => k.Measure).ThenBy(k => k.Channel))
                AppendBarReading(sb, key);
            return sb.ToString();
        }

        /// <summary>
        /// The bars — by measure number and channel — whose events read differently in
        /// <paramref name="other"/>, a later capture of the same channels, or stand in only one of
        /// the two (D497: the bars an edit changed, so that only they are tidied).
        /// </summary>
        public List<(int Measure, int Channel)> BarsDifferingFrom(ChannelEditSnapshot other)
        {
            var changed = new List<(int, int)>();
            foreach (var key in _byBar.Keys.Union(other._byBar.Keys).Distinct())
            {
                if (!_byBar.ContainsKey(key) || !other._byBar.ContainsKey(key)) { changed.Add(key); continue; }
                var a = new StringBuilder();
                var b = new StringBuilder();
                AppendBarReading(a, key);
                other.AppendBarReading(b, key);
                if (a.ToString() != b.ToString()) changed.Add(key);
            }
            return changed;
        }

        private void AppendBarReading(StringBuilder sb, (int Measure, int Channel) key)
        {
            {
                sb.Append(key.Measure).Append(':').Append(key.Channel).Append('[');
                // Read by start, a marker before whatever else starts with it (2026-12-12). A
                // bar keeps events that start together in the order they were made, and a
                // restore makes the copied events anew while a marker, carried by reference,
                // keeps its age: after an undo and a redo a key marker stood before the rest
                // it had stood after, the bar read as changed, and the agent's voices were no
                // longer taken out before it was applied again (C172; met when the agent
                // began putting its mode on every staff, D408 ninth amendment).
                foreach (var evt in _byBar[key]
                    .OrderBy(e => _placedByReference.TryGetValue(e, out var p) ? p.AbsoluteStartTime : e.AbsoluteStartTime)
                    .ThenBy(e => e is ChronLine ? 0 : 1))
                {
                    // An event carried by reference reads where it stood at the capture.
                    bool placed = _placedByReference.TryGetValue(evt, out var at);
                    sb.Append(evt.GetType().Name).Append(',')
                      .Append(placed ? at.AbsoluteStartTime : evt.AbsoluteStartTime).Append(',')
                      .Append((placed ? at.MetricChronons : evt.MetricChronons) ?? 0).Append(',')
                      .Append(evt.Channel).Append(',')
                      .Append(evt.AlteredByUser ? '1' : '0');
                    if (evt is ZyNote note)
                    {
                        sb.Append(',').Append(note.MidiNoteNum)
                          .Append(',').Append(note.Velocity)
                          .Append(',').Append((int)note.Accidental)
                          .Append(',').Append(note.IsSpellingManual ? '1' : '0')
                          .Append(',').Append((int)note.Tie);
                    }
                    else if (evt is ZyAMNote amNote)
                    {
                        sb.Append(',').Append(amNote.MidiNoteNum)
                          .Append(',').Append(amNote.Velocity);
                    }
                    else if (evt is ZyRest rest)
                    {
                        // A rest and an artifact are both ZyRest on the Row Studio's staff, told
                        // apart by their kind; a rest made an artifact or an artifact filled as a
                        // rest is a change (D390 twenty-second amendment, 2026-11-03).
                        sb.Append(',').Append((int)rest.SourceKind);
                    }
                    else if (evt is ZyChord chord)
                    {
                        // A chord's identity is its tones: a tone's pitch or velocity
                        // changed, a doubling added, a tone deleted, the root or the
                        // inversion re-read — all of these leave the chord's timing
                        // alone, and before 2026-10-10 read as "nothing changed", which
                        // kept every such edit off the undo stack (his report that day).
                        sb.Append(',').Append(chord.RootMidiNoteNum?.ToString() ?? "-")
                          .Append(',').Append(chord.Inversion?.ToString() ?? "-")
                          .Append(',').Append((int)chord.Tie)   // D386
                          .Append(",(");
                        // D445: each tone's own tie marks too — one note of a chord may be
                        // tied while the chord is not, and tying it alone is a change.
                        foreach (var tone in chord.Notes.OrderBy(n => n.MidiNoteNum))
                            sb.Append(tone.MidiNoteNum).Append('/').Append(tone.Velocity)
                              .Append('/').Append((int)tone.Accidental)
                              .Append('/').Append((int)tone.Tie).Append(' ');
                        sb.Append(')');
                    }
                    sb.Append(';');
                }
                sb.Append(']');
            }
        }

        /// <summary>
        /// A clone carrying the original's identity. An event type that cannot
        /// clone itself is carried by REFERENCE rather than dropped — a restore
        /// then puts the original object back untouched. That loses undo for
        /// whatever it holds, but never loses the event itself, which emptying
        /// the bar would otherwise do.
        /// </summary>
        private static ChannelEvent CopyOf(ChannelEvent evt)
        {
            if (evt is ICloneable cloneable && cloneable.Clone() is ChannelEvent clone)
            {
                clone.TakeIdentityOf(evt);
                // A chord's notes are cloned in order; each copy is the same note as the
                // one it was copied from, number included (D448 first amendment).
                if (evt is ZyChord chord && clone is ZyChord chordCopy
                    && chord.Notes.Count == chordCopy.Notes.Count)
                    for (int i = 0; i < chord.Notes.Count; i++)
                        chordCopy.Notes[i].TakeIdentityOf(chord.Notes[i]);
                return clone;
            }
            return evt;
        }
    }
}
