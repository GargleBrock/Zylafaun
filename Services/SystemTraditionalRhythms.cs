using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Services
{
    /// <summary>
    /// The system library of TRADITIONAL RHYTHMS: the fixed rhythms that ship compiled with
    /// the program. A traditional rhythm is at least one measure long, carries the meter it
    /// is written in, and stores an ABSOLUTE accent level per attack — the level is read as
    /// it stands and the meter is not consulted to compute it (ruling D213 and its third
    /// amendment, 2026-08-22). It has exactly one realization, which is what distinguishes
    /// it from a template.
    ///
    /// <para>Each is an ordinary <see cref="RhythmAsset"/>, so a traditional rhythm and a
    /// rhythm the user saves are the same kind of thing; only <see
    /// cref="RhythmAsset.IsSystemRhythm"/> tells them apart, and only as provenance.
    /// <see cref="RhythmAssetRegistry"/> seeds these into the store once per name; after
    /// that the user's copy stands, and one he deletes stays deleted. An untouched system
    /// copy is refreshed when the compiled definition changes.</para>
    ///
    /// <para>WHAT ships is the specification's §46–§48 entries that are a measure or more —
    /// the Afro-Caribbean and Latin-derived rhythms, the jazz and popular ones, Alla Zoppa,
    /// and the bossa-nova timeline of the engine specification's §11, the one entry carrying
    /// a derivation recipe. The entries shorter than a measure are CELLS and live in
    /// <see cref="SystemRhythmCells"/>; they carry no meter and no accents.</para>
    ///
    /// <para>Four entries stated in normalized form as one 2/4 bar — Tresillo, Habanera,
    /// Cinquillo and Alla Zoppa — are traditional rhythms and not cells, because 2/4 is how
    /// the tradition notates them; reading them as half of a 4/4 bar is modern rebarring,
    /// ours and not theirs (D213 third amendment). Alla Zoppa keeps its accent on the middle
    /// quarter, which no meter would give it and which is the figure's whole identity.</para>
    ///
    /// <para>The Bo Diddley Beat is NOT an entry: §47 asked for it as a second name over the
    /// Son Clave 3-2 geometry, and the user ruled on 2026-08-20 that the geometry is carried
    /// once and the glossary entry "Bo Diddley Beat" explains the relation. Do not re-add
    /// it.</para>
    ///
    /// <para>NOT ruled on, and left where they are: Four-on-the-Floor, Two-Beat and Backbeat
    /// each name one ROLE of a drum-kit texture rather than a complete rhythm, and may later
    /// belong inside a template instead. They stay here until he says otherwise.</para>
    /// </summary>
    public static class SystemTraditionalRhythms
    {
        /// <summary>
        /// Names the rhythm store once held from a system seeding and no longer should. A
        /// copy left by an earlier build is removed at the next seeding pass — but only while
        /// it still carries system provenance, so anything the user has edited, saved over or
        /// renamed to is his and stays.
        /// <para>"Bo Diddley Beat" shipped on 2026-08-20 and was retired the same day. The
        /// twenty-seven cell names below were seeded as rhythm assets between 2026-08-20 and
        /// 2026-08-22, when D213 made a cell a different kind that lives in no store; their
        /// copies go with them.</para>
        /// </summary>
        public static IReadOnlyList<string> Retired =>
            new[] { "Bo Diddley Beat" }
                .Concat(SystemRhythmCells.All.Select(c => c.Name))
                .ToList();

        /// <summary>Every traditional rhythm the program ships — 17. Rebuilt per call.</summary>
        public static IReadOnlyList<RhythmAsset> All => LatinRhythms
            .Concat(PopularRhythms)
            .Concat(new[] { AllaZoppa(), BossaNovaTimeline() })
            .ToList();

        // ── §46–§47 Afro-Caribbean and Latin-derived ── (10)

        private static IEnumerable<RhythmAsset> LatinRhythms => new[]
        {
            // One 2/4 bar of sixteenths, as the tradition notates them.
            Rhythm("Tresillo",        2, 4, 8, new[] { 0, 3, 6 }),             // 3+3+2
            Rhythm("Habanera",        2, 4, 8, new[] { 0, 3, 4, 6 }),          // 3+1+2+2
            Rhythm("Cinquillo",       2, 4, 8, new[] { 0, 2, 3, 5, 6 }),       // 2+1+2+1+2
            Rhythm("Double Tresillo", 4, 4, 16, new[] { 0, 3, 6, 9, 12, 14 }), // 3+3+3+3+2+2

            // The claves: five strokes over two bars of 4/4 on an eighth lattice.
            Rhythm("Son Clave 3-2",   4, 4, 8, new[] { 0, 3, 6, 10, 12 }, barCount: 2),
            Rhythm("Son Clave 2-3",   4, 4, 8, new[] { 2, 4, 8, 11, 14 }, barCount: 2),
            Rhythm("Rumba Clave 3-2", 4, 4, 8, new[] { 0, 3, 7, 10, 12 }, barCount: 2),
            Rhythm("Rumba Clave 2-3", 4, 4, 8, new[] { 2, 4, 8, 11, 15 }, barCount: 2),

            // Twelve eighths: two bars of 6/8, and one bar of 12/8.
            Rhythm("6/8 Clave Son",       6, 8, 6, new[] { 0, 2, 4, 7, 9 }, barCount: 2),
            Rhythm("Bembe Bell Timeline", 12, 8, 12, new[] { 0, 2, 4, 5, 7, 9, 11 })
        };

        // ── §48 Jazz and popular ── (5)

        private static IEnumerable<RhythmAsset> PopularRhythms => new[]
        {
            // The Charleston begins on the upbeat (his ruling 2026-09-02, D276 second
            // amendment): an eighth rest opens the measure, the first attack is the
            // and-of-1, the second holds from beat 3 and ties over into the next
            // cycle by the opening rest's length. Until that ruling it shipped
            // mis-phased as attacks on beat 1 and the 2-and, beginning on the
            // downbeat. NOTE the pair now shares its attack positions with Reverse
            // Charleston, differing only in the upbeat/tie-over — what Reverse
            // Charleston should hold under the corrected phase is an OPEN question
            // recorded with the amendment; it is left as it was until he rules.
            Rhythm("Charleston",         4, 4, 8, new[] { 1, 4 }, upbeatPositions: 1),
            Rhythm("Reverse Charleston", 4, 4, 8, new[] { 1, 4 }),        // beats 1-and, 3
            Rhythm("Four-on-the-Floor Pattern", 4, 4, 16, new[] { 0, 4, 8, 12 }),
            Rhythm("Two-Beat Pattern",          4, 4, 16, new[] { 0, 8 }),

            // Beats 2 and 4 accented — contrametric in 4/4, so the accent is stored and
            // could not be derived from the meter.
            Rhythm("Backbeat Pattern",          4, 4, 16, new[] { 4, 12 }, accented: new[] { 4, 12 })
        };

        /// <summary>
        /// §46: an eighth, an ACCENTED quarter, an eighth — 1+2+1 over four eighths of 2/4.
        /// The accent falls off the beat, where the meter would give none; the name means
        /// limping and that contrametric stress is the figure itself, so it is stored
        /// absolutely (D213 third amendment).
        /// </summary>
        private static RhythmAsset AllaZoppa() =>
            Rhythm("Alla Zoppa", 2, 4, 4, new[] { 0, 1, 3 }, accented: new[] { 1 });

        /// <summary>
        /// One fixed rhythm: attacks on a lattice of <paramref name="gridResolution"/>
        /// positions per bar over <paramref name="barCount"/> bars of the given signature.
        /// Every attack is level 1 (an unaccented attack) unless its position is listed in
        /// <paramref name="accented"/>, which makes it level 2 — the same accent-to-level
        /// mapping the studio's Save applies.
        /// </summary>
        private static RhythmAsset Rhythm(
            string name, int numerator, int denominator, int gridResolution, int[] onsets,
            int barCount = 1, int[]? accented = null, int upbeatPositions = 0)
        {
            var levels = new int[barCount * gridResolution];
            foreach (int onset in onsets)
                levels[onset] = accented != null && Array.IndexOf(accented, onset) >= 0 ? 2 : 1;

            return RhythmAsset.FromLevelGrid(
                name, new TimeSignature(numerator, denominator),
                barCount, gridResolution, levels,
                upbeatPositions: upbeatPositions)
                with
            { IsSystemRhythm = true };
        }

        /// <summary>
        /// The engine specification's §11 case: durations [3,3,4,3,3] over 16 sixteenths,
        /// accents [1,0,0,1,0] (§10.1). One 4/4 bar on a sixteenth grid, attacks at 0, 3, 6,
        /// 10, 13. Alone among the entries it carries its derivation recipe — the §19-style
        /// derivation: a period-3 clock truncated at 16 gives [3,3,3,3,3,1]; merging the last
        /// two gives [3,3,3,3,4]; rotation places the 4; the explicit accent vector finishes
        /// it, with the exact-count constraints as the check. A recipe records how ONE fixed
        /// rhythm was derived; it does not make the entry a template.
        /// </summary>
        private static RhythmAsset BossaNovaTimeline()
        {
            var recipe = new RhythmRecipe
            {
                Sources = new[]
                {
                    new RhythmSourceSet
                    {
                        Clocks = new[] { new PeriodicSourceSpec(3) },
                        SpanPositions = 16,
                        AccentSource = RhythmAccentSource.None
                    }
                },
                Pipeline = new RhythmTransformStep[]
                {
                    new MergeStep(StartIndex: 4, Count: 2),
                    new RotateStep(2),
                    new SetAccentsStep(new[] { 1, 0, 0, 1, 0 })
                },
                Constraints = new RhythmConstraints { ExactEvents = 5, ExactDuration = 16 }
            };

            // Accent 0 = an unaccented attack = grid level 1; accent 1 a level above
            // (the same 0-based mapping the studio's Save applies).
            var levels = new int[16];
            levels[0] = 2;
            levels[3] = 1;
            levels[6] = 1;
            levels[10] = 2;
            levels[13] = 1;

            return RhythmAsset.FromLevelGrid(
                "Bossa-Nova Timeline",
                new TimeSignature(4, 4),
                barCount: 1,
                gridResolution: 16,
                levels)
                with
            { Recipe = recipe, IsSystemRhythm = true };
        }
    }
}
