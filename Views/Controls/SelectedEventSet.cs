using System;
using System.Collections;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The events selected in one note lane of the piano roll, as a set that says when it
    /// changes (D561, his order 2026-12-01: "Group selection has not been implemented in the
    /// notation window yet. Do that"). Until then the lane held a plain set nobody else could
    /// watch, and the Notation saw only the one note or rest the view-model names; a group
    /// made in the roll (Shift+click, a box) never reached it.
    ///
    /// <para>The lane changes its selection in some forty places, often in several steps in
    /// one gesture (cleared, then filled). <see cref="Changed"/> is raised at every effective
    /// change; the lane gathers the notices of one gesture into one announcement.</para>
    /// </summary>
    public sealed class SelectedEventSet : IReadOnlyCollection<ChannelEvent>
    {
        private readonly HashSet<ChannelEvent> _events = new();

        /// <summary>Raised after every change that adds or removes an event.</summary>
        public event Action? Changed;

        public int Count => _events.Count;

        public bool Contains(ChannelEvent e) => _events.Contains(e);

        /// <summary>Adds the event; false when it was already there (nothing changed).</summary>
        public bool Add(ChannelEvent e)
        {
            if (!_events.Add(e)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Removes the event; false when it was not there (nothing changed).</summary>
        public bool Remove(ChannelEvent e)
        {
            if (!_events.Remove(e)) return false;
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            if (_events.Count == 0) return;
            _events.Clear();
            Changed?.Invoke();
        }

        public IEnumerator<ChannelEvent> GetEnumerator() => _events.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _events.GetEnumerator();
    }
}
