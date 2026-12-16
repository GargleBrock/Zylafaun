using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The interval table: a value of the style (ruling C149 and its amendments,
    // 2026-11-20).
    //
    // The counterpoint engine is one engine for music in the twelve pitch names.
    // The pitch names and their intervals are the engine's machinery; WHICH
    // interval is a member of which class is data, and belongs to the style.
    // A table sorts each of the twelve intervals within the octave, sounding
    // together, into one of the three classes of ConsonanceClass. The dissonance
    // method a style names (SimpleLookup or GrammarParser) reads the table it is
    // given and knows no interval by name.
    //
    // Before this ruling each table was a class of its own, a variant of the
    // treatment grammar that replaced one method. The four tables below are
    // those four, value for value.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One style's interval table: the class each interval sounding together is
    /// a member of. An interval of any size is reduced to within the octave.
    /// </summary>
    public sealed class IntervalTable
    {
        private readonly ConsonanceClass[] _classOf;

        /// <param name="id">The stable name a style, an agent or a saved file gives the table.</param>
        /// <param name="name">The name shown in the style refinement drawer.</param>
        /// <param name="classOfInterval">Twelve entries: the class of the unison and octave,
        /// the minor second, the major second, and so on up to the major seventh.</param>
        public IntervalTable(string id, string name, IReadOnlyList<ConsonanceClass> classOfInterval)
        {
            if (classOfInterval is null) throw new ArgumentNullException(nameof(classOfInterval));
            if (classOfInterval.Count != 12)
                throw new ArgumentException("An interval table has twelve entries, one for each interval within the octave.", nameof(classOfInterval));
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _classOf = classOfInterval.ToArray();
        }

        /// <summary>The stable name a style, an agent or a saved file gives the table.</summary>
        public string Id { get; }

        /// <summary>The name shown in the style refinement drawer.</summary>
        public string Name { get; }

        /// <summary>The twelve entries, from the unison and octave up to the major seventh.</summary>
        public IReadOnlyList<ConsonanceClass> ClassOfInterval => _classOf;

        /// <summary>The class of an interval of any size, in semitones, reduced to within the octave.</summary>
        public ConsonanceClass Classify(int semitones) => _classOf[((semitones % 12) + 12) % 12];

        public override string ToString() => Name;
    }

    /// <summary>
    /// The interval tables the program holds, by <see cref="IntervalTable.Id"/>,
    /// for a style to name one.
    /// </summary>
    public static class IntervalTables
    {
        private const ConsonanceClass P = ConsonanceClass.PerfectConsonance;
        private const ConsonanceClass I = ConsonanceClass.ImperfectConsonance;
        private const ConsonanceClass D = ConsonanceClass.Dissonance;

        //                                             unis m2 M2 m3 M3 P4 tt P5 m6 M6 m7 M7

        /// <summary>The Renaissance table (Fux, Jeppesen): unison, octave and fifth
        /// perfect; thirds and sixths imperfect; seconds, the fourth, the tritone
        /// and sevenths dissonant.</summary>
        public static IntervalTable Renaissance { get; } = new("renaissance",
            "Renaissance",                              new[] { P, D, D, I, I, D, D, P, I, I, D, D });

        /// <summary>The medieval table of the sustained-tenor practices (Aquitanian,
        /// Notre Dame; ruling 2026-07-08): as the Renaissance table, with the fourth
        /// a perfect consonance.</summary>
        public static IntervalTable Medieval { get; } = new("medieval",
            "Medieval",                                 new[] { P, D, D, I, I, P, D, P, I, I, D, D });

        /// <summary>The Franconian table of the Ars antiqua motet (Franco of Cologne,
        /// c. 1280): unison, octave, fourth and fifth concords; the thirds imperfect;
        /// seconds, the tritone, sevenths and the sixths dissonant.</summary>
        public static IntervalTable Franconian { get; } = new("franconian",
            "Franconian",                               new[] { P, D, D, I, I, P, D, P, D, D, D, D });

        /// <summary>The Enchiriadis table of early organum (Musica enchiriadis,
        /// c. 890s): unison, octave, fourth and fifth perfect; every other interval,
        /// thirds and sixths among them, dissonant.</summary>
        public static IntervalTable Enchiriadis { get; } = new("enchiriadis",
            "Enchiriadis",                              new[] { P, D, D, D, D, P, D, P, D, D, D, D });

        /// <summary>Every table, in the order the style refinement drawer lists them.</summary>
        public static IReadOnlyList<IntervalTable> All { get; } =
            new[] { Renaissance, Medieval, Franconian, Enchiriadis };

        /// <summary>The table read when a style, an agent or a saved file names none.</summary>
        public static IntervalTable Default => Renaissance;

        /// <summary>The table of that name; null when the name is null or unknown.</summary>
        public static IntervalTable? ById(string? id) =>
            id is null ? null : All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));
    }
}
