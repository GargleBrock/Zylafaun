using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Zylafaun.Services.Infrastructure
{
    /// <summary>
    /// The list of processes running now that may take a while (ruling D430, his order
    /// 2026-11-03: "We need an indicator that can tell the user that a process is running
    /// in the background"). A process announces itself with <see cref="Begin"/> and is
    /// off the list when the returned entry is disposed:
    /// <code>using var work = LongRunningWork.Begin("Opening Symphony 4.mid");</code>
    /// <para>Any thread may begin or end an entry, and a caller needs no window (D78).
    /// The indicator (<c>Views.Controls.LongRunningWorkIndicator</c>) reads this list
    /// on its own thread; nothing here knows it exists.</para>
    /// </summary>
    public static class LongRunningWork
    {
        private static readonly object _gate = new();
        private static readonly List<Entry> _running = new();

        /// <summary>Raised on the thread that began or ended an entry, after the list
        /// has changed. A handler must not assume it runs on any particular thread.</summary>
        public static event Action? Changed;

        /// <summary>Puts a process on the list. <paramref name="name"/> is shown to the
        /// user as written, so name the process and what it acts on.</summary>
        public static Entry Begin(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A running process needs a name to show.", nameof(name));
            var entry = new Entry(name);
            lock (_gate) _running.Add(entry);
            Changed?.Invoke();
            return entry;
        }

        /// <summary>The processes on the list now, earliest begun first.</summary>
        public static IReadOnlyList<Snapshot> Running
        {
            get
            {
                lock (_gate)
                    return _running.Select(e => new Snapshot(e.Name, e.Elapsed)).ToList();
            }
        }

        private static void End(Entry entry)
        {
            bool removed;
            lock (_gate) removed = _running.Remove(entry);
            if (removed) Changed?.Invoke();
        }

        /// <summary>One process on the list. Disposing it takes it off; a second
        /// dispose does nothing.</summary>
        public sealed class Entry : IDisposable
        {
            private readonly Stopwatch _clock = Stopwatch.StartNew();

            internal Entry(string name) => Name = name;

            /// <summary>The name shown to the user.</summary>
            public string Name { get; }

            /// <summary>How long the process has been running.</summary>
            public TimeSpan Elapsed => _clock.Elapsed;

            public void Dispose() => End(this);
        }

        /// <summary>A process's name and running time at the moment
        /// <see cref="Running"/> was read.</summary>
        public readonly record struct Snapshot(string Name, TimeSpan Elapsed);
    }
}
