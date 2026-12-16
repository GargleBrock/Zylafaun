using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Zylafaun.Models;

namespace Zylafaun.Models.Symbols
{
    /// <summary>
    /// Describes the shape of data associated with a symbol entry.
    /// </summary>
    public enum SymbolValueType
    {
        None = 0,
        Boolean,
        Integer,
        FloatingPoint,
        String,
        IntArray,
        Note,
        Interval,
        Chord,
        NoteList,
        NoteListArray,
        ChordList,
        ChordListArray
    }

    /// <summary>
    /// Identifies the provenance of a symbol entry.
    /// </summary>
    public enum SymbolSource
    {
        Unspecified = 0,
        User,
        Generator,
        Imported,
        Blackboard
    }

    /// <summary>
    /// Immutable value describing a single symbol binding.
    /// </summary>
    public sealed record SymbolValue(
        ZySymbol Symbol,
        SymbolValueType ValueType,
        object? Value,
        SymbolSource Source,
        DateTimeOffset Timestamp);

    /// <summary>
    /// Snapshot for sharing symbol sets without exposing internal mutability.
    /// </summary>
    public sealed record SymbolSetSnapshot(long Version, ImmutableDictionary<ZySymbol, SymbolValue> Symbols)
    {
        public static SymbolSetSnapshot Empty { get; } = new(0, ImmutableDictionary<ZySymbol, SymbolValue>.Empty);

        public bool IsEmpty => Symbols.Count == 0;
    }

    /// <summary>
    /// High-performance symbol collection supporting constant time lookups and immutable snapshots.
    /// </summary>
    public sealed class SymbolSet
    {
        private readonly Dictionary<ZySymbol, SymbolValue> _symbols = new();
        private readonly object _sync = new();
        private long _version;

        public long Version => Volatile.Read(ref _version);

        public int Count
        {
            get
            {
                lock (_sync) return _symbols.Count;
            }
        }

        public bool Contains(ZySymbol symbol)
        {
            lock (_sync) return _symbols.ContainsKey(symbol);
        }

        public bool TryGetValue(ZySymbol symbol, out SymbolValue value)
        {
            lock (_sync) return _symbols.TryGetValue(symbol, out value!);
        }

        public IReadOnlyList<SymbolValue> GetAll()
        {
            lock (_sync) return _symbols.Values.ToArray();
        }

        public bool Upsert(
            ZySymbol symbol,
            object? value,
            SymbolValueType valueType = SymbolValueType.None,
            SymbolSource source = SymbolSource.Unspecified)
        {
            var entry = new SymbolValue(symbol, valueType, value, source, DateTimeOffset.UtcNow);
            lock (_sync)
            {
                if (_symbols.TryGetValue(symbol, out var existing) && existing == entry)
                {
                    return false;
                }

                _symbols[symbol] = entry;
                Interlocked.Increment(ref _version);
                return true;
            }
        }

        public bool Remove(ZySymbol symbol)
        {
            lock (_sync)
            {
                if (!_symbols.Remove(symbol))
                {
                    return false;
                }

                Interlocked.Increment(ref _version);
                return true;
            }
        }

        public void Clear()
        {
            lock (_sync)
            {
                if (_symbols.Count == 0)
                {
                    return;
                }

                _symbols.Clear();
                Interlocked.Increment(ref _version);
            }
        }

        public SymbolSetSnapshot Snapshot()
        {
            lock (_sync)
            {
                var version = Version;
                if (_symbols.Count == 0)
                {
                    return new SymbolSetSnapshot(version, ImmutableDictionary<ZySymbol, SymbolValue>.Empty);
                }

                var immutable = _symbols.ToImmutableDictionary(kvp => kvp.Key, kvp => kvp.Value);
                return new SymbolSetSnapshot(version, immutable);
            }
        }
    }
}
