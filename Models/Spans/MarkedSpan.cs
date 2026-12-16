using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zylafaun.Models.Spans
{
    /// <summary>
    /// A named span of the timeline marked by the user, in absolute chronons, half-open
    /// <c>[Start, End)</c> — ruling D480 (his order 2026-11-09): "span definition and access
    /// should be available to any method that needs it." The spans live in
    /// <see cref="MarkedSpans"/>; today there is one, <see cref="MarkedSpans.EditSpan"/>,
    /// "the singular current marked span in the piano roll (or notation window when we get
    /// there)"; more will come, each with a name of its own.
    ///
    /// <para>A span is set end by end: <see cref="SetStart"/> then <see cref="SetEnd"/>, in
    /// either order — the two are kept in time order whichever was given first, so a span
    /// marked from right to left is the same span. It <see cref="IsSet"/> only when both
    /// ends stand and differ. <see cref="Changed"/> is raised at every change, so a drawing
    /// or a method waiting on the span follows it.</para>
    ///
    /// <para>CHANNELS (D480 fourth amendment, his order 2026-11-11): "By default, the editing
    /// span applies to all channels. However, we must have the ability to assign only a
    /// specific channel or channels to that span. This would allow us to apply various
    /// transforms or actions on just the channels selected for that span." A span applies to
    /// every channel until channels are chosen (<see cref="SetChannels"/>,
    /// <see cref="ToggleChannel"/>); an action asks <see cref="AppliesTo"/>. Clearing the span
    /// returns it to every channel.</para>
    /// </summary>
    public sealed class MarkedSpan : INotifyPropertyChanged
    {
        private ulong? _start;
        private ulong? _end;

        /// <summary>The channels chosen, in order; null while the span applies to every channel.</summary>
        private SortedSet<int>? _channels;

        public MarkedSpan(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>The span's name; "EditSpan" for the one the piano roll marks today.</summary>
        public string Name { get; }

        /// <summary>The earlier end, in absolute chronons, or null while none is marked.</summary>
        public ulong? Start => _start;

        /// <summary>The later end (exclusive), in absolute chronons, or null while none is marked.</summary>
        public ulong? End => _end;

        /// <summary>True when one end stands, whichever it was given as.</summary>
        public bool HasStart => _start.HasValue;

        /// <summary>True when the other end stands too.</summary>
        public bool HasEnd => _end.HasValue;

        /// <summary>True when both ends stand and the span has length.</summary>
        public bool IsSet => _start.HasValue && _end.HasValue && _end.Value > _start.Value;

        /// <summary>The span's length in chronons; 0 until it is set.</summary>
        public ulong Length => IsSet ? _end!.Value - _start!.Value : 0UL;

        /// <summary>Raised at every change of either end and at a clear.</summary>
        public event EventHandler? Changed;

        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Marks the first end. With the other end standing later, the two keep time order.</summary>
        public void SetStart(ulong chronon)
        {
            _start = chronon;
            Normalize();
            Announce();
        }

        /// <summary>Marks the second end. With the other end standing later, the two keep time order.</summary>
        public void SetEnd(ulong chronon)
        {
            _end = chronon;
            Normalize();
            Announce();
        }

        /// <summary>Marks both ends at once, in either order.</summary>
        public void Set(ulong a, ulong b)
        {
            _start = a;
            _end = b;
            Normalize();
            Announce();
        }

        /// <summary>Removes both ends and any channels chosen. Nothing is announced when nothing stood.</summary>
        public void Clear()
        {
            if (!_start.HasValue && !_end.HasValue && _channels == null) return;
            _start = null;
            _end = null;
            _channels = null;
            Announce();
        }

        // ── Channels (D480 fourth amendment) ──

        /// <summary>True while the span applies to every channel — the default.</summary>
        public bool AppliesToAllChannels => _channels == null;

        /// <summary>The channels chosen, lowest first; empty while the span applies to every channel.</summary>
        public IReadOnlyList<int> Channels => _channels == null ? Array.Empty<int>() : new List<int>(_channels);

        /// <summary>True when an action over the span acts on <paramref name="channel"/>.</summary>
        public bool AppliesTo(int channel) => _channels == null || _channels.Contains(channel);

        /// <summary>
        /// Chooses the channels the span applies to; null or none returns it to every channel.
        /// </summary>
        public void SetChannels(IEnumerable<int>? channels)
        {
            var chosen = channels == null ? null : new SortedSet<int>(channels);
            if (chosen is { Count: 0 }) chosen = null;
            if (chosen == null ? _channels == null : _channels != null && _channels.SetEquals(chosen)) return;
            _channels = chosen;
            Announce();
        }

        /// <summary>
        /// One channel in or out: while the span applies to every channel, choosing a channel
        /// makes the span apply to that channel alone; after that each channel is added or
        /// taken away, and taking away the last returns the span to every channel.
        /// </summary>
        public void ToggleChannel(int channel)
        {
            if (_channels == null) { SetChannels(new[] { channel }); return; }
            var next = new SortedSet<int>(_channels);
            if (!next.Remove(channel)) next.Add(channel);
            SetChannels(next);
        }

        // ── Undo (his report 2026-11-12: "Control-Z doesn't work on the span adjustments/settings") ──

        /// <summary>
        /// Everything about the span an undo puts back: both ends and the channels chosen
        /// (null while it applies to every channel).
        /// </summary>
        public readonly struct State
        {
            public State(ulong? start, ulong? end, IReadOnlyList<int>? channels)
            {
                Start = start;
                End = end;
                Channels = channels;
            }

            public ulong? Start { get; }
            public ulong? End { get; }
            public IReadOnlyList<int>? Channels { get; }

            /// <summary>True when both states hold the same ends and the same channels.</summary>
            public bool SameAs(State other)
                => Start == other.Start && End == other.End
                   && (Channels == null ? other.Channels == null
                       : other.Channels != null && System.Linq.Enumerable.SequenceEqual(Channels, other.Channels));
        }

        /// <summary>The span as it stands, for an undo record.</summary>
        public State Capture() => new(_start, _end, _channels == null ? null : new List<int>(_channels));

        /// <summary>Puts the span back as <paramref name="state"/> holds it, and announces the change.</summary>
        public void Restore(State state)
        {
            _start = state.Start;
            _end = state.End;
            _channels = state.Channels is { Count: > 0 } chosen ? new SortedSet<int>(chosen) : null;
            Normalize();
            Announce();
        }

        /// <summary>True when <paramref name="chronon"/> lies in the span: at or after its start, before its end.</summary>
        public bool Contains(ulong chronon)
            => IsSet && chronon >= _start!.Value && chronon < _end!.Value;

        /// <summary>True when the span and <c>[from, to)</c> share any time.</summary>
        public bool Overlaps(ulong from, ulong to)
            => IsSet && from < _end!.Value && to > _start!.Value;

        private void Normalize()
        {
            if (_start.HasValue && _end.HasValue && _start.Value > _end.Value)
                (_start, _end) = (_end, _start);
        }

        private void Announce()
        {
            OnPropertyChanged(nameof(Start));
            OnPropertyChanged(nameof(End));
            OnPropertyChanged(nameof(HasStart));
            OnPropertyChanged(nameof(HasEnd));
            OnPropertyChanged(nameof(IsSet));
            OnPropertyChanged(nameof(Length));
            OnPropertyChanged(nameof(AppliesToAllChannels));
            OnPropertyChanged(nameof(Channels));
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public override string ToString()
        {
            string where = IsSet ? $"[{_start}, {_end})"
                : HasStart ? $"[{_start}, …)"
                : HasEnd ? $"[… , {_end})"
                : "(not set)";
            string channels = _channels == null ? "" : " channels " + string.Join(", ", _channels);
            return $"{Name} {where}{channels}";
        }
    }

    /// <summary>
    /// The marked spans, reachable from any method (D480). <see cref="EditSpan"/> is the
    /// one the piano roll marks today; <see cref="Named"/> makes or finds another by name
    /// for the spans to come.
    /// </summary>
    public static class MarkedSpans
    {
        private static readonly Dictionary<string, MarkedSpan> _spans = new(StringComparer.Ordinal);

        /// <summary>The name of the one span the piano roll marks today.</summary>
        public const string EditSpanName = "EditSpan";

        /// <summary>
        /// The edit span: the span the piano roll's cursor lane marks, which edits, transforms
        /// and agents act over (and the notation window when it comes). Always the same object,
        /// so a method may keep a reference to it. Called the ActiveSpan until D480 fourth
        /// amendment (his words 2026-11-11: "active span is a poor name for it because we will
        /// have other spans that will be active at different times. This needs to be renamed
        /// edit span").
        /// </summary>
        public static MarkedSpan EditSpan { get; } = Named(EditSpanName);

        /// <summary>The span named <paramref name="name"/>, made on first use.</summary>
        public static MarkedSpan Named(string name)
        {
            lock (_spans)
            {
                if (!_spans.TryGetValue(name, out var span))
                {
                    span = new MarkedSpan(name);
                    _spans[name] = span;
                }
                return span;
            }
        }

        /// <summary>Every span made so far.</summary>
        public static IReadOnlyCollection<MarkedSpan> All
        {
            get { lock (_spans) return new List<MarkedSpan>(_spans.Values); }
        }
    }
}
