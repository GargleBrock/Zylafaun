using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Services
{
    /// <summary>
    /// The system cell library: the fixed rhythm cells that ship compiled with the program.
    /// Each is a <see cref="RhythmCell"/> — an ordered sequence of events, each an exact
    /// chronon length with its notated form (D213 fourth and fifth amendments,
    /// 2026-08-26), with no meter and no accents (D213 and its first amendment,
    /// 2026-08-22); the unit a placement sounds at remains the placement's choice.
    ///
    /// <para>WHAT ships is taken from the complete-catalog specification,
    /// <c>Design, etc/Parameterized_Rhythm_Templates_Implementation.md</c>: its §44 medieval
    /// rhythmic modes, §45 classical metric feet, and the sub-measure figures of §46 and
    /// §48. Every length sequence below is that document's, unchanged — the modes and feet
    /// are given there in normalized units (Short = 1, Long = 2), which is exactly the form
    /// a cell keeps.</para>
    ///
    /// <para>WHAT NO LONGER ships here: the seventeen entries that are one measure or more
    /// and carry their meter moved to <see cref="SystemTraditionalRhythms"/> under D213's
    /// third amendment, and the time signatures the modes and feet were given on 2026-08-20
    /// are gone with the move — that assignment was invented to fill a field the sources
    /// leave empty, and a cell has no such field. Scotch Snap's stored accent went the same
    /// way: it fell on the beat, so any meter reproduces it.</para>
    ///
    /// <para>Aliases are NOT shipped as separate entries (§62): Scottish Snap, Lombard
    /// Rhythm and Lombardic Rhythm are the one Scotch Snap, and Cretic the one Amphimacer.
    /// Names are ASCII. Several cells share a geometry under different names — the six
    /// rhythmic modes repeat six of the metric feet, Gallop repeats Dactyl and Reverse
    /// Gallop repeats Anapest — and §61 registers both sets, so both ship.</para>
    ///
    /// <para>Cells are compiled-only: they are not seeded into any store and cannot be
    /// authored yet. A tab for creating rhythmic palettes is where authoring will be
    /// addressed (ISS-181).</para>
    /// </summary>
    public static class SystemRhythmCells
    {
        /// <summary>
        /// Every cell the program ships — 49. ONE array, built once at first touch
        /// (D213 fifth amendment, his order 2026-08-26: the cells never change after
        /// creation, so they are created once, as efficiently as possible; when
        /// user-authored cells arrive the array is simply rebuilt, nothing cleverer).
        /// Callers do not mutate.
        /// </summary>
        public static IReadOnlyList<RhythmCell> All => _all;

        private static readonly ImmutableArray<RhythmCell> _all;
        private static readonly Dictionary<string, RhythmCell> _byName;
        private static readonly Dictionary<string, RhythmCell> _byNameOrAlias;

        // A static constructor, not field initializers: the alias table is declared
        // further down the file, and field initializers run in declaration order —
        // an initializer here would read it as null.
        static SystemRhythmCells()
        {
            _all = BuildLibrary();
            _byName = BuildExactNameIndex();
            _byNameOrAlias = BuildLooseNameIndex();
        }

        /// <summary>The cell of that name, or null. Names are compared exactly.</summary>
        public static RhythmCell? ByName(string name) =>
            name != null && _byName.TryGetValue(name, out var cell) ? cell : null;

        private static ImmutableArray<RhythmCell> BuildLibrary()
        {
            var cells = ImmutableArray.CreateBuilder<RhythmCell>(49);

            // ── §44 Medieval rhythmic modes ── (6)
            // Short = 1 unit, Long = 2, authored at eighths — the unit a placed cell
            // defaults to. The first six metric feet below carry the same geometries
            // under their classical names.
            cells.Add(Cell("Rhythmic Mode I (Trochee)",   8, 2, 1));
            cells.Add(Cell("Rhythmic Mode II (Iamb)",     8, 1, 2));
            cells.Add(Cell("Rhythmic Mode III (Dactyl)",  8, 2, 1, 1));
            cells.Add(Cell("Rhythmic Mode IV (Anapest)",  8, 1, 1, 2));
            cells.Add(Cell("Rhythmic Mode V (Spondee)",   8, 2, 2));
            cells.Add(Cell("Rhythmic Mode VI (Tribrach)", 8, 1, 1, 1));

            // ── §45 Classical metric feet ── (18) — authored at eighths, as above.
            cells.Add(Cell("Iamb",         8, 1, 2));
            cells.Add(Cell("Trochee",      8, 2, 1));
            cells.Add(Cell("Dactyl",       8, 2, 1, 1));
            cells.Add(Cell("Anapest",      8, 1, 1, 2));
            cells.Add(Cell("Spondee",      8, 2, 2));
            cells.Add(Cell("Tribrach",     8, 1, 1, 1));
            cells.Add(Cell("Amphibrach",   8, 1, 2, 1));
            cells.Add(Cell("Amphimacer",   8, 2, 1, 2));   // the Cretic
            cells.Add(Cell("Bacchius",     8, 1, 2, 2));
            cells.Add(Cell("Antibacchius", 8, 2, 2, 1));
            cells.Add(Cell("Molossus",     8, 2, 2, 2));
            cells.Add(Cell("Choriamb",     8, 2, 1, 1, 2));
            cells.Add(Cell("Ionic Major",  8, 2, 2, 1, 1));
            cells.Add(Cell("Ionic Minor",  8, 1, 1, 2, 2));
            cells.Add(Cell("Paeon I",      8, 2, 1, 1, 1));
            cells.Add(Cell("Paeon II",     8, 1, 2, 1, 1));
            cells.Add(Cell("Paeon III",    8, 1, 1, 2, 1));
            cells.Add(Cell("Paeon IV",     8, 1, 1, 1, 2));

            // ── Sub-measure named figures (§46, §48; classical catalog §5.3) ── (9)
            // Authored at SIXTEENTHS — the unit those catalogs state: Scotch Snap is
            // an accented sixteenth then a dotted eighth, [3,1] the dotted
            // eighth–sixteenth. The geometry stays unit-free through Lengths, and a
            // placement re-values it (the catalog's "scaling is allowed"): [3,1]
            // placed at eighths is the dotted quarter–eighth.
            cells.Add(Cell("Scotch Snap",    16, 1, 3));
            cells.Add(Cell("Gallop",         16, 2, 1, 1));
            cells.Add(Cell("Reverse Gallop", 16, 1, 1, 2));

            // The dotted families. Reverse Dotted shares Scotch Snap's geometry under
            // its own name, as the catalog keeps both names (its §5.3 against §5.1)
            // and as the modes repeat the feet here.
            cells.Add(Cell("Dotted",                16, 3, 1));
            cells.Add(Cell("Reverse Dotted",        16, 1, 3));
            cells.Add(Cell("Double-Dotted",         16, 7, 1));
            cells.Add(Cell("Reverse Double-Dotted", 16, 1, 7));

            // His order 2026-08-25 (D244): the dotted-note-then-two figure and its
            // reverse — at sixteenth units exactly the dotted quarter followed by two
            // sixteenths he named. The catalogs name no such figure, so the NAMES
            // carry the geometry the way the help page writes the other dotted cells;
            // they are the implementer's wording, his to rename.
            cells.Add(Cell("Dotted 6+1+1",          16, 6, 1, 1));
            cells.Add(Cell("Reverse Dotted 1+1+6",  16, 1, 1, 6));

            // ── The triplet cells (ISS-197 step 4; his membership order 2026-08-26,
            // confirmed "exactly as I typed them") ── (16)
            // Four base figures, a plain note then a three-note triplet group — at his
            // four fraction labels, which are the cells' authored units:
            //   1/2  half    + triplet quarters
            //   1/4  quarter + triplet eighths
            //   1/8  eighth  + triplet eighths
            //   1/16 eighth  + triplet sixteenths
            // — then the four with the triplet group first, then the eight again with a
            // tie joining the plain note and the triplet note beside it (on the note's
            // right when the note leads, on its left when the triplet leads). The NAMES
            // are the implementer's wording, his to rename, per the D244 precedent.
            var half = new MetricLength(2);
            var quarter = new MetricLength(4);
            var eighth = new MetricLength(8);
            var tripletQuarter = new MetricLength(4, 0, 3, 2);
            var tripletEighth = new MetricLength(8, 0, 3, 2);
            var tripletSixteenth = new MetricLength(16, 0, 3, 2);

            foreach (bool tied in new[] { false, true })
            {
                string suffix = tied ? " Tied" : "";
                cells.Add(NoteThenTriplet($"Half + Triplet Quarters{suffix}",      2, half, tripletQuarter, tied));
                cells.Add(NoteThenTriplet($"Quarter + Triplet Eighths{suffix}",    4, quarter, tripletEighth, tied));
                cells.Add(NoteThenTriplet($"Eighth + Triplet Eighths{suffix}",     8, eighth, tripletEighth, tied));
                cells.Add(NoteThenTriplet($"Eighth + Triplet Sixteenths{suffix}", 16, eighth, tripletSixteenth, tied));
                cells.Add(TripletThenNote($"Triplet Quarters + Half{suffix}",      2, tripletQuarter, half, tied));
                cells.Add(TripletThenNote($"Triplet Eighths + Quarter{suffix}",    4, tripletEighth, quarter, tied));
                cells.Add(TripletThenNote($"Triplet Eighths + Eighth{suffix}",     8, tripletEighth, eighth, tied));
                cells.Add(TripletThenNote($"Triplet Sixteenths + Eighth{suffix}", 16, tripletSixteenth, eighth, tied));
            }

            return cells.MoveToImmutable();
        }

        /// <summary>A plain note then three triplet notes; tied joins the note to the first triplet note.</summary>
        private static RhythmCell NoteThenTriplet(string name, int unit, MetricLength note, MetricLength triplet, bool tied) =>
            RhythmCell.FromNotes(name, unit,
                Duration.FromMetric(note, tied ? TieFlags.Right : TieFlags.None),
                Duration.FromMetric(triplet, tied ? TieFlags.Left : TieFlags.None),
                Duration.FromMetric(triplet),
                Duration.FromMetric(triplet));

        /// <summary>Three triplet notes then a plain note; tied joins the last triplet note to the note.</summary>
        private static RhythmCell TripletThenNote(string name, int unit, MetricLength triplet, MetricLength note, bool tied) =>
            RhythmCell.FromNotes(name, unit,
                Duration.FromMetric(triplet),
                Duration.FromMetric(triplet),
                Duration.FromMetric(triplet, tied ? TieFlags.Right : TieFlags.None),
                Duration.FromMetric(note, tied ? TieFlags.Left : TieFlags.None));

        private static Dictionary<string, RhythmCell> BuildExactNameIndex()
        {
            var index = new Dictionary<string, RhythmCell>(_all.Length, StringComparer.Ordinal);
            foreach (var cell in _all)
                index[cell.Name] = cell;
            return index;
        }

        private static Dictionary<string, RhythmCell> BuildLooseNameIndex()
        {
            var index = new Dictionary<string, RhythmCell>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in _all)
                index[cell.Name] = cell;
            foreach (var (alias, cellName) in Aliases)
                if (_byName.TryGetValue(cellName, out var cell))
                    index.TryAdd(alias, cell);
            return index;
        }

        /// <summary>
        /// The catalog's alias names (v1.1 §62; classical catalog §5.1 and §4): each
        /// resolves to one shipped cell without shipping a duplicate entry. Compared
        /// case-insensitively by <see cref="ByNameOrAlias"/>.
        /// </summary>
        private static readonly (string Alias, string CellName)[] Aliases =
        {
            ("Scottish Snap",    "Scotch Snap"),
            ("Lombard Rhythm",   "Scotch Snap"),
            ("Lombardic Rhythm", "Scotch Snap"),
            ("Cretic",           "Amphimacer"),
            ("Amphimacer / Cretic", "Amphimacer")
        };

        /// <summary>
        /// The cell of that name or alias, or null. The name is compared
        /// case-insensitively, and the alias table above is searched after the names —
        /// "cretic" and "Lombard Rhythm" both resolve. <see cref="ByName"/> stays the
        /// exact-name lookup for stored references.
        /// </summary>
        public static RhythmCell? ByNameOrAlias(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            return _byNameOrAlias.TryGetValue(name.Trim(), out var cell) ? cell : null;
        }

        private static RhythmCell Cell(string name, int unitDenominator, params int[] units) =>
            RhythmCell.FromUnits(name, unitDenominator, units);
    }
}
