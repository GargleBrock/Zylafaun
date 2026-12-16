using System.Collections.Immutable;

namespace Zylafaun.Models.Resources.Rhythms
{
    /// <summary>
    /// One event of a rhythm cell: its exact time as a chronon length, and its notated
    /// form as a <see cref="ZyNote"/> whose duration model carries note value, dots and
    /// tie flags (ruling D213 fourth amendment, 2026-08-26, reshaped by the fifth
    /// amendment the same day: per event ONE record holding both halves, never two
    /// parallel lists).
    /// </summary>
    public readonly record struct RhythmCellEvent
    {
        /// <summary>
        /// The event's exact length on the chronon base (one whole note =
        /// <c>ChrononTime.CHRONONS_PER_WHOLE_NOTE</c>), at the cell's authored unit.
        /// The chronon base divides by 3 exactly, so tuplet values are native.
        /// </summary>
        public required ulong Chronons { get; init; }

        /// <summary>
        /// The notated form. Only its duration model is meaningful to the cell —
        /// a cell has no pitch and no dynamics. The instance is created once with
        /// the cell and never changed.
        /// </summary>
        public required ZyNote Note { get; init; }
    }

    /// <summary>
    /// A rhythm cell: an ordered sequence of events, each an exact chronon length with
    /// its notated form (D213 fourth and fifth amendments, 2026-08-26) — and no meter
    /// and no accents (D213 and its first amendment, 2026-08-22). It is shorter than a
    /// rhythm by construction — an event sequence too small to be a rhythm, usable as a
    /// piece from which rhythms are built.
    ///
    /// <para>What makes a cell SHORT is its EVENT COUNT, not its duration (D254,
    /// 2026-08-28): a cell holds at most <see cref="MaximumEvents"/> indefinite-pitch
    /// events, and nothing about its length in time is bounded. The system cells that
    /// ship in <c>SystemRhythmCells</c> are held to a tighter eight by their own guard
    /// test — eight is what the program itself writes, thirty-two is what a cell may
    /// be (D254 first amendment, his order for user-authored cells).</para>
    ///
    /// <para>A cell carries no METER because it is not written in one. It carries no
    /// ACCENTS because an accent is a contrast against a beat, and where no beat is
    /// established there is nothing for an off-beat accent to be off of — a cell's
    /// accents are computed when it is placed on the Cellular Rhythms line, from that
    /// tab's time signature and the cell's position in the measure, and they change when
    /// the cell is moved. The unit value a PLACED cell sounds at remains the placement's
    /// choice (D213 point 6): the cell's events are authored at
    /// <see cref="AuthoredUnitDenominator"/>, and a placement re-values them by the
    /// ratio of the two units.</para>
    ///
    /// <para>Cells are immutable and created once, at their creation site's expense —
    /// every derived view below is precomputed in the factory, never per access (his
    /// order 2026-08-26: they are not going to be changed, so create them as
    /// efficiently as possible; when user-authored cells arrive, the library array is
    /// simply rebuilt).</para>
    /// </summary>
    public sealed record RhythmCell
    {
        /// <summary>The cell's name — its identity in the cell library.</summary>
        public required string Name { get; init; }

        /// <summary>
        /// The note value one authored length unit was worth when the cell was written
        /// (8 = eighths, 16 = sixteenths). This is the unit the events' chronon lengths
        /// and notated forms are expressed at; a placement's own unit choice re-values
        /// them by ratio.
        /// </summary>
        public required int AuthoredUnitDenominator { get; init; }

        /// <summary>The events in order: per event, its chronon length and its notated form.</summary>
        public required ImmutableArray<RhythmCellEvent> Events { get; init; }

        /// <summary>The cell's whole length in chronons at the authored unit. Precomputed.</summary>
        public required ulong TotalChronons { get; init; }

        /// <summary>
        /// The unit-free geometry: the event lengths in authored units, verbatim as the
        /// sources state them ("3+3+2"). This is the form consumers that work on a unit
        /// lattice read — the template quote operation, the strip's spacing, the
        /// placement arithmetic — and the form that identifies a cell's shape.
        /// Precomputed; equal to the pre-2026-08-26 <c>Lengths</c> definition.
        /// </summary>
        public required ImmutableArray<int> Lengths { get; init; }

        /// <summary>
        /// The same geometry read as attack positions rather than lengths: 0, then each
        /// running total. A cell of lengths 3,3,2 attacks at 0, 3 and 6. Precomputed.
        /// </summary>
        public required ImmutableArray<int> Onsets { get; init; }

        /// <summary>The cell's whole length in authored units. Precomputed.</summary>
        public required int TotalUnits { get; init; }

        /// <summary>
        /// Whether any event is a tuplet member. A tuplet-bearing cell's plate shows
        /// no name text — the notation, with its tuplet brace, says what the name
        /// would (his order 2026-08-26). Precomputed.
        /// </summary>
        public required bool HasTuplet { get; init; }

        /// <summary>How many events the cell holds.</summary>
        public int EventCount => Events.Length;

        /// <summary>
        /// The most events any cell may hold (D254 first amendment, 2026-08-28: "for the user
        /// the event limit should be 32"). Both factories refuse a longer sequence, so the
        /// limit holds for a cell the user authors as well as for one written in code. The
        /// SHIPPED system library is held to a tighter eight by its own guard test
        /// (D254): eight is what the program itself writes, thirty-two is what a cell may be.
        /// </summary>
        public const int MaximumEvents = 32;

        /// <summary>
        /// Builds a cell from event lengths counted in units of 1/<paramref name="unitDenominator"/>
        /// (a power of two: 1..256). Every length must be a notatable count of that unit —
        /// 2^k, 3·2^k (dotted), 7·2^k (double-dotted) or 15·2^k (triple-dotted) — because
        /// each event's notated form is derived here, once. Lengths below 1 are refused:
        /// an event of no length is not an event. More than <see cref="MaximumEvents"/>
        /// events are refused (D254 first amendment).
        /// </summary>
        public static RhythmCell FromUnits(string name, int unitDenominator, params int[] units)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A cell's name must be non-empty.", nameof(name));
            ArgumentNullException.ThrowIfNull(units);
            if (units.Length == 0)
                throw new ArgumentException("A cell must hold at least one event.", nameof(units));
            if (units.Length > MaximumEvents)
                throw new ArgumentException($"A cell holds at most {MaximumEvents} events; {units.Length} were given.", nameof(units));
            if (unitDenominator < 1 || unitDenominator > 256 || (unitDenominator & (unitDenominator - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(unitDenominator), "The authored unit must be a power of two between 1 and 256.");
            foreach (int length in units)
                if (length < 1)
                    throw new ArgumentOutOfRangeException(nameof(units), "Every event length must be at least 1.");

            ulong chrononsPerUnit = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)unitDenominator;

            var events = ImmutableArray.CreateBuilder<RhythmCellEvent>(units.Length);
            var onsets = ImmutableArray.CreateBuilder<int>(units.Length);
            ulong totalChronons = 0;
            int totalUnits = 0;
            foreach (int length in units)
            {
                ulong chronons = (ulong)length * chrononsPerUnit;
                var note = new ZyNote
                {
                    MetricChronons = chronons,
                    MetricLength = MetricForUnits(length, unitDenominator, name),
                };
                events.Add(new RhythmCellEvent { Chronons = chronons, Note = note });
                onsets.Add(totalUnits);
                totalChronons += chronons;
                totalUnits += length;
            }

            return new RhythmCell
            {
                Name = name.Trim(),
                AuthoredUnitDenominator = unitDenominator,
                Events = events.MoveToImmutable(),
                TotalChronons = totalChronons,
                Lengths = ImmutableArray.Create(units),
                Onsets = onsets.MoveToImmutable(),
                TotalUnits = totalUnits,
                HasTuplet = false // FromUnits speaks only plain and dotted values
            };
        }

        /// <summary>
        /// Builds a cell from unit-free event lengths, authored at eighths — the unit a
        /// placed cell defaults to. Kept for callers that state only the geometry.
        /// </summary>
        public static RhythmCell FromLengths(string name, params int[] lengths) =>
            FromUnits(name, 8, lengths);

        /// <summary>
        /// Builds a cell from explicit notated values — the factory for cells the unit
        /// arithmetic of <see cref="FromUnits"/> cannot express: tuplet members and tied
        /// figures (each <see cref="Duration"/> carries note value, dots, tuplet and tie
        /// flags). The unit-free <see cref="Lengths"/> geometry is DERIVED here: every
        /// event's chronon length divided by their greatest common divisor — for a
        /// triplet cell that lattice divides by 3, which is what the chronon base
        /// exists to make exact. More than <see cref="MaximumEvents"/> events are
        /// refused (D254 first amendment).
        /// </summary>
        public static RhythmCell FromNotes(string name, int unitDenominator, params Duration[] notes)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A cell's name must be non-empty.", nameof(name));
            ArgumentNullException.ThrowIfNull(notes);
            if (notes.Length == 0)
                throw new ArgumentException("A cell must hold at least one event.", nameof(notes));
            if (notes.Length > MaximumEvents)
                throw new ArgumentException($"A cell holds at most {MaximumEvents} events; {notes.Length} were given.", nameof(notes));
            if (unitDenominator < 1 || unitDenominator > 256 || (unitDenominator & (unitDenominator - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(unitDenominator), "The authored unit must be a power of two between 1 and 256.");

            var events = ImmutableArray.CreateBuilder<RhythmCellEvent>(notes.Length);
            ulong totalChronons = 0;
            ulong latticeUnit = 0;
            bool hasTuplet = false;
            foreach (var duration in notes)
            {
                ulong chronons = duration.Metric.GetDurationInChronons();
                if (chronons == 0)
                    throw new ArgumentException($"Cell '{name}': an event of no length is not an event.", nameof(notes));
                events.Add(new RhythmCellEvent
                {
                    Chronons = chronons,
                    // The written value as authored (set after the length, so it stands as
                    // the note's current written value) and the tie it carries.
                    Note = new ZyNote { MetricChronons = chronons, MetricLength = duration.Metric, Tie = duration.Tie }
                });
                totalChronons += chronons;
                latticeUnit = GreatestCommonDivisor(latticeUnit, chronons);
                hasTuplet |= duration.Metric.TupletDivisor > 1;
            }

            var lengths = ImmutableArray.CreateBuilder<int>(notes.Length);
            var onsets = ImmutableArray.CreateBuilder<int>(notes.Length);
            int totalUnits = 0;
            foreach (var cellEvent in events)
            {
                int length = checked((int)(cellEvent.Chronons / latticeUnit));
                lengths.Add(length);
                onsets.Add(totalUnits);
                totalUnits += length;
            }

            return new RhythmCell
            {
                Name = name.Trim(),
                AuthoredUnitDenominator = unitDenominator,
                Events = events.MoveToImmutable(),
                TotalChronons = totalChronons,
                Lengths = lengths.MoveToImmutable(),
                Onsets = onsets.MoveToImmutable(),
                TotalUnits = totalUnits,
                HasTuplet = hasTuplet
            };
        }

        private static ulong GreatestCommonDivisor(ulong a, ulong b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }

        /// <summary>
        /// The notated form of <paramref name="count"/> units of 1/<paramref name="unitDenominator"/>:
        /// a plain, dotted, double- or triple-dotted note value, exactly. Any other count
        /// has no single-note notation and is refused — a tied figure is authored as two
        /// events whose notes carry tie flags, not as one unnotatable length.
        /// </summary>
        private static MetricLength MetricForUnits(int count, int unitDenominator, string cellName)
        {
            int mantissa = count;
            int powerOfTwo = 0;
            while ((mantissa & 1) == 0) { mantissa >>= 1; powerOfTwo++; }

            int dots = mantissa switch { 1 => 0, 3 => 1, 7 => 2, 15 => 3, _ => -1 };
            if (dots < 0)
                throw new ArgumentException(
                    $"Cell '{cellName}': an event of {count} units of 1/{unitDenominator} is not a notatable single note value.");

            // count/unitDenominator wholes = mantissa·2^powerOfTwo / unitDenominator:
            // the undotted base is 1/(unitDenominator / 2^(powerOfTwo + dots)).
            int divisor = 1 << (powerOfTwo + dots);
            if (unitDenominator % divisor != 0 || unitDenominator / divisor < 1)
                throw new ArgumentException(
                    $"Cell '{cellName}': an event of {count} units of 1/{unitDenominator} exceeds the notatable range.");

            return new MetricLength(unitDenominator / divisor, dots);
        }

        /// <summary>The lengths in the form the sources state them: "3+3+2".</summary>
        public string DescribeLengths() => string.Join("+", Lengths);

        public override string ToString() => $"{Name} ({DescribeLengths()})";
    }
}
