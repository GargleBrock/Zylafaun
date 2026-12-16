using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// One coarse content-changed notification over a measure list (plan OD-M3, resolved
    /// under D298). The model already announces everything needed — this class only
    /// aggregates it:
    /// <list type="bullet">
    /// <item><see cref="ObservableCollection{T}.CollectionChanged"/> on the measure list —
    /// measures added, inserted, removed, and the undo snapshot restore (which mutates the
    /// same collection);</item>
    /// <item><see cref="Measure.PropertyChanged"/> ("ChannelBars") — a bar replaced,
    /// initialized, or the channel array resized;</item>
    /// <item><see cref="ChannelBar.EventsChanged"/> — one event per completed edit
    /// operation in a bar (already batch-deferred at the model);</item>
    /// <item>D556 (his report 2026-11-29, "Changes in the piano roll window are not
    /// consistently reflected in the notation window"): <see cref="ChannelEvent.PropertyChanged"/>
    /// on every event of every bar and on every tone of every chord — a pitch, a spelling, a
    /// length, a start, a tie changed IN PLACE adds and removes nothing, so no bar announces
    /// it, and the roll, the Event Properties window and the keypad make such changes in more
    /// than a hundred places. Properties the Notation does not draw (the selection, velocity,
    /// aftertouch, the performed length, the bookkeeping) are not passed on;</item>
    /// <item>D556: <see cref="ChannelMetadata.PropertyChanged"/> on each of the composition's
    /// channels, for the settings the Notation draws from — the name, the instrument (which
    /// chooses the clefs, D552), the staff type, the parameters (a clef set up), the score
    /// order, the kind and the level.</item>
    /// </list>
    /// Works over a Composition's or an InputWorkspace's measures alike — both expose the
    /// same collection type. A structural announcement re-walks the measures and bars and
    /// hooks the ones not yet hooked (and unhooks the ones gone); a bar's announcement hooks
    /// that bar's events again. Dispose to unhook everything.
    ///
    /// <para><see cref="ContentChanged"/> is raised synchronously on the announcing
    /// thread (model edits happen on the UI thread) and is NOT debounced here — a burst
    /// of operations raises a burst of events; the consumer chooses its own settling
    /// delay.</para>
    /// </summary>
    public sealed class CompositionChangeRelay : IDisposable
    {
        private readonly ObservableCollection<Measure> _measures;
        private readonly Composition? _composition;
        private readonly HashSet<Measure> _hookedMeasures = new(ReferenceEqualityComparer.Instance);
        // Each hooked bar with the events (and chord tones) hooked in it.
        private readonly Dictionary<ChannelBar, List<ChannelEvent>> _hookedBars = new(ReferenceEqualityComparer.Instance);
        private readonly List<ChannelMetadata> _hookedChannels = new();
        private bool _disposed;

        /// <summary>
        /// The event properties whose change the Notation does not draw: the selection (drawn
        /// by colour, without a new layout), velocity and aftertouch (the velocity lane's), the
        /// performed length and time, and the program's bookkeeping.
        /// </summary>
        private static readonly HashSet<string> NotDrawn = new(StringComparer.Ordinal)
        {
            nameof(ChannelEvent.IsSelected),
            nameof(ChannelEvent.IsMuted),
            nameof(ChannelEvent.AlteredByUser),
            nameof(ChannelEvent.EventId),
            nameof(ChannelEvent.PerformedChronons),
            nameof(ChannelEvent.EffectivePerformedChronons),
            nameof(ChannelEvent.PerformedEndTime),
            nameof(ChannelEvent.PerformanceTicks),
            nameof(ZyNote.Velocity),
            nameof(ZyNote.OffVelocity),
            nameof(ZyNote.EffectiveVelocity),
            nameof(ZyNote.SemiologicalOffset),
            nameof(ZyNote.SetVelocity),
            nameof(ZyNote.AftertouchAnchors),
            nameof(ZyNote.AftertouchSegmentKinds),
        };

        /// <summary>The channel settings the Notation draws from (D556).</summary>
        private static readonly HashSet<string> ChannelSettingsDrawn = new(StringComparer.Ordinal)
        {
            nameof(ChannelMetadata.Name),
            nameof(ChannelMetadata.Instrument),
            nameof(ChannelMetadata.StaffType),
            nameof(ChannelMetadata.Parameters),
            nameof(ChannelMetadata.ScoreOrder),
            nameof(ChannelMetadata.ChannelKind),
            nameof(ChannelMetadata.HierarchyLevel),
        };

        public event EventHandler? ContentChanged;

        /// <summary>Relays changes in <paramref name="measures"/>, and, when
        /// <paramref name="composition"/> is given, in its channels' settings.</summary>
        public CompositionChangeRelay(ObservableCollection<Measure> measures, Composition? composition = null)
        {
            _measures = measures ?? throw new ArgumentNullException(nameof(measures));
            _composition = composition;
            _measures.CollectionChanged += OnMeasuresCollectionChanged;
            HookMembers();
        }

        private void OnMeasuresCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (_disposed) return;
            HookMembers();
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnMeasurePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_disposed) return;
            if (e.PropertyName != nameof(Measure.ChannelBars) && e.PropertyName != nameof(Measure.ChannelCount))
                return;
            HookMembers();
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnBarEventsChanged(object? sender, EventArgs e)
        {
            if (_disposed) return;
            // Events may have come and gone: the bar's own are hooked again.
            if (sender is ChannelBar bar && _hookedBars.ContainsKey(bar)) HookBarEvents(bar);
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnEventPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_disposed) return;
            if (e.PropertyName != null && NotDrawn.Contains(e.PropertyName)) return;
            // A chord's tones changed: the chord's bar is hooked again, so a new tone is heard.
            if (e.PropertyName == nameof(ZyChord.Notes) && sender is ZyChord chord
                && chord.OwningBar is { } bar && _hookedBars.ContainsKey(bar))
                HookBarEvents(bar);
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnChannelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_disposed) return;
            if (e.PropertyName == null || !ChannelSettingsDrawn.Contains(e.PropertyName)) return;
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Brings the hooks level with the current structure: measures and bars not yet hooked
        /// are hooked (a bar with its events), those no longer present are unhooked. Bars that
        /// stay keep their hooks — their own announcements keep their events' hooks current —
        /// so a re-walk costs one pass over the bars, not over every note.
        /// </summary>
        private void HookMembers()
        {
            var measuresNow = new HashSet<Measure>(ReferenceEqualityComparer.Instance);
            var barsNow = new HashSet<ChannelBar>(ReferenceEqualityComparer.Instance);
            foreach (var measure in _measures)
            {
                if (measure == null) continue;
                measuresNow.Add(measure);
                foreach (var bar in measure.ChannelBars)
                    if (bar != null) barsNow.Add(bar);
            }

            foreach (var m in _hookedMeasures.Where(m => !measuresNow.Contains(m)).ToList())
            {
                m.PropertyChanged -= OnMeasurePropertyChanged;
                _hookedMeasures.Remove(m);
            }
            foreach (var m in measuresNow)
                if (_hookedMeasures.Add(m)) m.PropertyChanged += OnMeasurePropertyChanged;

            foreach (var bar in _hookedBars.Keys.Where(b => !barsNow.Contains(b)).ToList())
                UnhookBar(bar);
            foreach (var bar in barsNow)
            {
                if (_hookedBars.ContainsKey(bar)) continue;
                bar.EventsChanged += OnBarEventsChanged;
                _hookedBars[bar] = new List<ChannelEvent>();
                HookBarEvents(bar);
            }

            HookChannels();
        }

        /// <summary>Hooks the bar's events and its chords' tones afresh.</summary>
        private void HookBarEvents(ChannelBar bar)
        {
            var hooked = _hookedBars[bar];
            foreach (var ev in hooked) ev.PropertyChanged -= OnEventPropertyChanged;
            hooked.Clear();
            foreach (var ev in bar.Events)
            {
                if (ev == null) continue;
                ev.PropertyChanged += OnEventPropertyChanged;
                hooked.Add(ev);
                if (ev is ZyChord chord)
                    foreach (var tone in chord.Notes)
                    {
                        tone.PropertyChanged += OnEventPropertyChanged;
                        hooked.Add(tone);
                    }
            }
        }

        private void UnhookBar(ChannelBar bar)
        {
            bar.EventsChanged -= OnBarEventsChanged;
            foreach (var ev in _hookedBars[bar]) ev.PropertyChanged -= OnEventPropertyChanged;
            _hookedBars.Remove(bar);
        }

        // The channel list has no notice of its own; a channel added or removed resizes every
        // measure's bars, which re-walks here.
        private void HookChannels()
        {
            foreach (var c in _hookedChannels) c.PropertyChanged -= OnChannelPropertyChanged;
            _hookedChannels.Clear();
            if (_composition == null) return;
            foreach (var c in _composition.ChannelMetadata.Values)
            {
                if (c == null) continue;
                c.PropertyChanged += OnChannelPropertyChanged;
                _hookedChannels.Add(c);
            }
        }

        /// <summary>How many events and chord tones are hooked (for tests).</summary>
        internal int HookedEventCount => _hookedBars.Values.Sum(l => l.Count);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _measures.CollectionChanged -= OnMeasuresCollectionChanged;
            foreach (var m in _hookedMeasures) m.PropertyChanged -= OnMeasurePropertyChanged;
            _hookedMeasures.Clear();
            foreach (var bar in _hookedBars.Keys.ToList()) UnhookBar(bar);
            foreach (var c in _hookedChannels) c.PropertyChanged -= OnChannelPropertyChanged;
            _hookedChannels.Clear();
        }
    }
}
