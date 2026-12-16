using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Phase 1 catalogue translation of CHANT_MODAL_DUCTUS_CATALOGUE_V0_1 into runtime
    /// <see cref="Mode"/> instances. Each entry is a literal restatement of the YAML spec
    /// so that the source can be diffed against this file.
    ///
    /// Conventions:
    /// <list type="bullet">
    ///   <item>IDs follow <c>mode{N}_{function}_{familyName}</c> (lower-snake, no spaces).</item>
    ///   <item>Genre tags map: office_psalm_tone, canticle_tone, introit_tone,
    ///         antiphon_psalm_linkage are Mode-level tags applied to per-mode entries.
    ///         <see cref="ModalFunction.PhraseBody"/> entries are tagged
    ///         <see cref="GenreTag.AllChantGenres"/> per the global <c>Corpus</c> spec.</item>
    ///   <item>Per the rename decision, the spec's <c>Corpus</c> function maps to
    ///         <see cref="ModalFunction.PhraseBody"/>.</item>
    ///   <item>Parametric / variable-length entries are skipped with
    ///         <c>// DEFERRED: parametric ductus</c> comments.</item>
    /// </list>
    /// </summary>
    public static class BuiltInModalDuctusCatalogue
    {
        // Genre tag bundles (the spec lists the same set on every per-mode entry).
        private static readonly IReadOnlyList<GenreTag> _perModeGenres = new[]
        {
            GenreTag.OfficePsalmTone,
            GenreTag.CanticleTone,
            GenreTag.IntroitTone,
            GenreTag.AntiphonPsalmLinkage,
        };

        private static readonly IReadOnlyList<GenreTag> _phraseBodyGenres = new[]
        {
            GenreTag.AllChantGenres,
        };

        // ────────────────────────────────────────────────────────────────────
        // Mode builders. Each returns a Mode enriched with per-function ductus.
        // ────────────────────────────────────────────────────────────────────

        public static Mode Mode1 { get; } = Build(BuiltInModes.Mode1,
            initium: new List<Ductus>
            {
                // sourceAttestedOfficePsalmTone: absSkeleton [F,G,A], target A, ductus [-2,-1,0]
                new()
                {
                    Id = "mode1_initium_source_attested_office_psalm_tone",
                    Name = "Mode 1 Initium (office psalm tone)",
                    ModeNumber = 1,
                    ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, -1, 0 },
                    Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres,
                    Expandable = false,
                },
                new()
                {
                    Id = "mode1_initium_direct_tenor_entry",
                    Name = "Mode 1 Initium (direct tenor entry)",
                    ModeNumber = 1, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.A,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode1_initium_final_to_tenor_leap",
                    Name = "Mode 1 Initium (final to tenor leap)",
                    ModeNumber = 1, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -4, 0 }, Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.D, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode1_initium_final_to_tenor_pentatonic_ascent",
                    Name = "Mode 1 Initium (final to tenor pentatonic ascent)",
                    ModeNumber = 1, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -4, -2, -1, 0 }, Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.D, DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(1, DiatonicPitch.A),
            flex: FlexFamilies(1, DiatonicPitch.A),
            mediatio: new List<Ductus>
            {
                MediatioFamily(1, "circumscriptive_upper_neighbor", DiatonicPitch.A, new[] { 0, +1, 0, -1, 0 }),
                MediatioFamily(1, "upper_neighbor", DiatonicPitch.A, new[] { 0, +1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(1, DiatonicPitch.A),
            terminatio: TerminatioCommonFamilies(1, DiatonicPitch.D));

        public static Mode Mode2 { get; } = Build(BuiltInModes.Mode2,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode2_initium_source_attested_office_psalm_tone",
                    Name = "Mode 2 Initium (office psalm tone)",
                    ModeNumber = 2, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, 0 }, Target = DiatonicPitch.F,
                    AbsoluteSkeleton = new[] { DiatonicPitch.D, DiatonicPitch.F },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode2_initium_direct_tenor_entry",
                    Name = "Mode 2 Initium (direct tenor entry)",
                    ModeNumber = 2, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.F,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode2_initium_final_to_tenor_third",
                    Name = "Mode 2 Initium (final to tenor third)",
                    ModeNumber = 2, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, 0 }, Target = DiatonicPitch.F,
                    AbsoluteSkeleton = new[] { DiatonicPitch.D, DiatonicPitch.F },
                    EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(2, DiatonicPitch.F),
            flex: FlexFamilies(2, DiatonicPitch.F),
            mediatio: new List<Ductus>
            {
                MediatioFamily(2, "lower_neighbor", DiatonicPitch.F, new[] { 0, -1, 0 }),
                MediatioFamily(2, "upper_neighbor", DiatonicPitch.F, new[] { 0, +1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(2, DiatonicPitch.F),
            terminatio: new List<Ductus>
            {
                TerminatioFamily(2, "descending_stepwise", DiatonicPitch.D, new[] { +2, +1, 0 }, EvidenceClass.SourceAttested),
                TerminatioFamily(2, "simple_upper_step", DiatonicPitch.D, new[] { +1, 0 }, EvidenceClass.SourceAttested),
                // Circumscriptive figure (upper-neighbor, lower-neighbor, final) added so
                // mode 2 has the same kind of cadence variety as the common-family modes.
                TerminatioFamily(2, "circumscriptive", DiatonicPitch.D, new[] { +1, -1, 0 }, EvidenceClass.CorpusExpected),
            });

        public static Mode Mode3 { get; } = Build(BuiltInModes.Mode3,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode3_initium_source_attested_office_psalm_tone",
                    Name = "Mode 3 Initium (office psalm tone)",
                    ModeNumber = 3, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -3, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode3_initium_direct_tenor_entry",
                    Name = "Mode 3 Initium (direct tenor entry)",
                    ModeNumber = 3, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.C,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode3_initium_lower_modal_pole_to_tenor",
                    Name = "Mode 3 Initium (lower modal pole to tenor)",
                    ModeNumber = 3, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -3, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(3, DiatonicPitch.C),
            flex: FlexFamilies(3, DiatonicPitch.C),
            mediatio: new List<Ductus>
            {
                MediatioFamily(3, "upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0 }),
                MediatioFamily(3, "circumscriptive_upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0, -1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(3, DiatonicPitch.C),
            // Mode 3 spec lists no primaryCadentialTargets explicitly; functional target field
            // includes E,G,A,B,C. Use E (the final) as the canonical Terminatio target.
            terminatio: TerminatioCommonFamilies(3, DiatonicPitch.E));

        public static Mode Mode4 { get; } = Build(BuiltInModes.Mode4,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode4_initium_source_attested_office_psalm_tone",
                    Name = "Mode 4 Initium (office psalm tone)",
                    ModeNumber = 4, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0, -1, 0 }, Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.A, DiatonicPitch.G, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    // alternateToneFamily (modeled on C tenor variant)
                    Id = "mode4_initium_alternate_tone_family",
                    Name = "Mode 4 Initium (alternate tone, C tenor)",
                    ModeNumber = 4, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0, -1, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.C, DiatonicPitch.B, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode4_initium_direct_tenor_entry",
                    Name = "Mode 4 Initium (direct tenor entry)",
                    ModeNumber = 4, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.A,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode4_initium_lower_neighbor_tenor_confirmation",
                    Name = "Mode 4 Initium (lower-neighbor tenor confirmation)",
                    ModeNumber = 4, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0, -1, 0 }, Target = DiatonicPitch.A,
                    EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(4, DiatonicPitch.A),
            flex: FlexFamilies(4, DiatonicPitch.A),
            mediatio: new List<Ductus>
            {
                MediatioFamily(4, "upper_neighbor", DiatonicPitch.A, new[] { 0, +1, 0 }),
                MediatioFamily(4, "lower_neighbor", DiatonicPitch.A, new[] { 0, -1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(4, DiatonicPitch.A),
            terminatio: TerminatioCommonFamilies(4, DiatonicPitch.E));

        public static Mode Mode5 { get; } = Build(BuiltInModes.Mode5,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode5_initium_source_attested_office_psalm_tone",
                    Name = "Mode 5 Initium (office psalm tone)",
                    ModeNumber = 5, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -4, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode5_initium_direct_tenor_entry",
                    Name = "Mode 5 Initium (direct tenor entry)",
                    ModeNumber = 5, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.C,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode5_initium_triadic_or_pentatonic_ascent_to_tenor",
                    Name = "Mode 5 Initium (triadic/pentatonic ascent to tenor)",
                    ModeNumber = 5, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -4, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(5, DiatonicPitch.C),
            flex: FlexFamilies(5, DiatonicPitch.C),
            mediatio: new List<Ductus>
            {
                MediatioFamily(5, "upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0 }),
                MediatioFamily(5, "circumscriptive_upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0, -1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(5, DiatonicPitch.C),
            terminatio: TerminatioCommonFamilies(5, DiatonicPitch.F));

        public static Mode Mode6 { get; } = Build(BuiltInModes.Mode6,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode6_initium_source_attested_office_psalm_tone",
                    Name = "Mode 6 Initium (office psalm tone)",
                    ModeNumber = 6, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, -1, 0 }, Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode6_initium_direct_tenor_entry",
                    Name = "Mode 6 Initium (direct tenor entry)",
                    ModeNumber = 6, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.A,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode6_initium_stepwise_ascent_to_tenor",
                    Name = "Mode 6 Initium (stepwise ascent to tenor)",
                    ModeNumber = 6, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, -1, 0 }, Target = DiatonicPitch.A,
                    AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
                    EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(6, DiatonicPitch.A),
            flex: FlexFamilies(6, DiatonicPitch.A),
            mediatio: new List<Ductus>
            {
                MediatioFamily(6, "circumscriptive_upper_neighbor", DiatonicPitch.A, new[] { 0, +1, 0, -1, 0 }),
                MediatioFamily(6, "upper_neighbor", DiatonicPitch.A, new[] { 0, +1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(6, DiatonicPitch.A),
            terminatio: TerminatioCommonFamilies(6, DiatonicPitch.F));

        public static Mode Mode7 { get; } = Build(BuiltInModes.Mode7,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode7_initium_source_attested_office_psalm_tone",
                    Name = "Mode 7 Initium (office psalm tone)",
                    ModeNumber = 7, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, -1, 0 }, Target = DiatonicPitch.D,
                    AbsoluteSkeleton = new[] { DiatonicPitch.B, DiatonicPitch.C, DiatonicPitch.D },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode7_initium_direct_tenor_entry",
                    Name = "Mode 7 Initium (direct tenor entry)",
                    ModeNumber = 7, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.D,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode7_initium_final_to_tenor_leap",
                    Name = "Mode 7 Initium (final to tenor leap)",
                    ModeNumber = 7, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -4, 0 }, Target = DiatonicPitch.D,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.D },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode7_initium_final_to_tenor_modal_ascent",
                    Name = "Mode 7 Initium (final to tenor modal ascent)",
                    ModeNumber = 7, ModalFunction = ModalFunction.Initium,
                    // G,A,C,D against target D = -4,-3,-1,0
                    Offsets = new[] { -4, -3, -1, 0 }, Target = DiatonicPitch.D,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.A, DiatonicPitch.C, DiatonicPitch.D },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(7, DiatonicPitch.D),
            flex: FlexFamilies(7, DiatonicPitch.D),
            mediatio: new List<Ductus>
            {
                // spec target: "D_or_A_depending_formula_level" — using D (the tenor) as canonical anchor.
                MediatioFamily(7, "upper_neighbor", DiatonicPitch.D, new[] { 0, +1, 0 }),
                MediatioFamily(7, "circumscriptive_upper_neighbor", DiatonicPitch.D, new[] { 0, +1, 0, -1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(7, DiatonicPitch.D),
            terminatio: TerminatioCommonFamilies(7, DiatonicPitch.G));

        public static Mode Mode8 { get; } = Build(BuiltInModes.Mode8,
            initium: new List<Ductus>
            {
                new()
                {
                    Id = "mode8_initium_source_attested_office_psalm_tone",
                    Name = "Mode 8 Initium (office psalm tone)",
                    ModeNumber = 8, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -3, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.SourceAttested,
                    GenreTags = _perModeGenres, Expandable = false,
                },
                new()
                {
                    Id = "mode8_initium_direct_tenor_entry",
                    Name = "Mode 8 Initium (direct tenor entry)",
                    ModeNumber = 8, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { 0 }, Target = DiatonicPitch.C,
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode8_initium_final_to_tenor_leap",
                    Name = "Mode 8 Initium (final to tenor leap)",
                    ModeNumber = 8, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -3, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode8_initium_final_to_tenor_pentatonic_ascent",
                    Name = "Mode 8 Initium (final to tenor pentatonic ascent)",
                    ModeNumber = 8, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -3, -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.G, DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
                new()
                {
                    Id = "mode8_initium_intermediate_degree_to_tenor",
                    Name = "Mode 8 Initium (intermediate degree to tenor)",
                    ModeNumber = 8, ModalFunction = ModalFunction.Initium,
                    Offsets = new[] { -2, 0 }, Target = DiatonicPitch.C,
                    AbsoluteSkeleton = new[] { DiatonicPitch.A, DiatonicPitch.C },
                    EvidenceClass = EvidenceClass.ScholarlyFunctional, GenreTags = _perModeGenres,
                },
            },
            tenor: TenorRecitation(8, DiatonicPitch.C),
            flex: FlexFamilies(8, DiatonicPitch.C),
            mediatio: new List<Ductus>
            {
                MediatioFamily(8, "upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0 }),
                MediatioFamily(8, "circumscriptive_upper_neighbor", DiatonicPitch.C, new[] { 0, +1, 0, -1, 0 }),
            },
            phraseBody: PhraseBodyFamilies(8, DiatonicPitch.C),
            terminatio: new List<Ductus>
            {
                // Mode 8 has primaryCadentialTargets [G, C]. Emit common families against the final (G).
                TerminatioFamily(8, "descending_stepwise_to_final", DiatonicPitch.G, new[] { +2, +1, 0 }, EvidenceClass.SourceAttested),
                TerminatioFamily(8, "simple_upper_step_to_final", DiatonicPitch.G, new[] { +1, 0 }, EvidenceClass.SourceAttested),
                TerminatioFamily(8, "lower_neighbor_to_final", DiatonicPitch.G, new[] { -1, 0 }, EvidenceClass.SourceAttested),
                // Circumscriptive figure (upper-neighbor, lower-neighbor, final) parallels
                // the same shape added to the common-family helper used by other modes.
                TerminatioFamily(8, "circumscriptive_to_final", DiatonicPitch.G, new[] { +1, -1, 0 }, EvidenceClass.CorpusExpected),
                // DEFERRED: parametric ductus  "[C -> B/A -> G modal descent]"
            });

        /// <summary>The eight enriched modes, ready to feed into <see cref="DuctusLibrary"/>.</summary>
        public static IReadOnlyList<Mode> All { get; } = new[]
        {
            Mode1, Mode2, Mode3, Mode4, Mode5, Mode6, Mode7, Mode8,
        };

        /// <summary>Convenience: build a populated <see cref="DuctusLibrary"/> from this catalogue.</summary>
        public static DuctusLibrary CreateLibrary() => new(All);

        // ────────────────────────────────────────────────────────────────────
        // Helper builders. Kept private to make the per-mode entries readable.
        // ────────────────────────────────────────────────────────────────────

        private static Mode Build(
            Mode skeleton,
            IReadOnlyList<Ductus> initium,
            IReadOnlyList<Ductus> tenor,
            IReadOnlyList<Ductus> flex,
            IReadOnlyList<Ductus> mediatio,
            IReadOnlyList<Ductus> phraseBody,
            IReadOnlyList<Ductus> terminatio) => new()
            {
                Number = skeleton.Number,
                ModalFamily = skeleton.ModalFamily,
                Final = skeleton.Final,
                Tenor = skeleton.Tenor,
                FinalToTenorInterval = skeleton.FinalToTenorInterval,
                PrivilegedStructuralPitches = skeleton.PrivilegedStructuralPitches,
                InitiumDuctus = initium,
                TenorDuctus = tenor,
                FlexDuctus = flex,
                MediatioDuctus = mediatio,
                PhraseBodyDuctus = phraseBody,
                TerminatioDuctus = terminatio,
            };

        // Tenor pool. The single source-attested "recitation_repetition" entry caused
        // every word in every chant unit to recite on identical tenor material across
        // seeds. The added "flex_and_return" entry is a scholarly-functional alternate
        // that drops to the lower neighbor mid-recitation before returning to the tenor,
        // giving the seed a real choice and producing audible variety on the tenor pole.
        private static IReadOnlyList<Ductus> TenorRecitation(int modeNumber, DiatonicPitch tenor) => new[]
        {
            new Ductus
            {
                Id = $"mode{modeNumber}_tenor_recitation_repetition",
                Name = $"Mode {modeNumber} Tenor (recitation repetition)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.Tenor,
                Offsets = new[] { 0, 0, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.SourceAttested,
                GenreTags = _perModeGenres, Expandable = true,
            },
            new Ductus
            {
                Id = $"mode{modeNumber}_tenor_flex_and_return",
                Name = $"Mode {modeNumber} Tenor (internal flex and return)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.Tenor,
                Offsets = new[] { 0, -1, 0, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.ScholarlyFunctional,
                GenreTags = _perModeGenres, Expandable = true,
            },
        };

        private static IReadOnlyList<Ductus> FlexFamilies(int modeNumber, DiatonicPitch tenor) => new[]
        {
            new Ductus
            {
                Id = $"mode{modeNumber}_flex_simple_lower_inflection",
                Name = $"Mode {modeNumber} Flex (simple lower inflection)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.Flex,
                Offsets = new[] { 0, -1 }, Target = tenor,
                EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
            },
            new Ductus
            {
                Id = $"mode{modeNumber}_flex_lower_inflection_and_return",
                Name = $"Mode {modeNumber} Flex (lower inflection and return)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.Flex,
                Offsets = new[] { 0, -1, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
            },
        };

        private static Ductus MediatioFamily(int modeNumber, string suffix, DiatonicPitch target, IReadOnlyList<int> offsets) => new()
        {
            Id = $"mode{modeNumber}_mediatio_{suffix}",
            Name = $"Mode {modeNumber} Mediatio ({suffix.Replace('_', ' ')})",
            ModeNumber = modeNumber, ModalFunction = ModalFunction.Mediatio,
            Offsets = offsets, Target = target,
            EvidenceClass = EvidenceClass.SourceAttested, GenreTags = _perModeGenres,
        };

        // PhraseBody (= spec "Corpus") emits the literal families from the global block.
        // modal_pole_transfer is parametric and intentionally skipped. The third entry
        // ("lower neighbor field") balances the existing upper-neighbor variant so phrase
        // bodies don't always drift above the tenor — important for variety in modes
        // whose tenor sits high in the ambitus.
        private static IReadOnlyList<Ductus> PhraseBodyFamilies(int modeNumber, DiatonicPitch tenor) => new[]
        {
            new Ductus
            {
                Id = $"mode{modeNumber}_phrasebody_tenor_field",
                Name = $"Mode {modeNumber} PhraseBody (tenor field)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.PhraseBody,
                Offsets = new[] { 0, 0, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.ScholarlyFunctional,
                GenreTags = _phraseBodyGenres, Expandable = true,
            },
            new Ductus
            {
                Id = $"mode{modeNumber}_phrasebody_tenor_neighbor_field",
                Name = $"Mode {modeNumber} PhraseBody (tenor neighbor field)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.PhraseBody,
                Offsets = new[] { 0, +1, 0, -1, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.ScholarlyFunctional,
                GenreTags = _phraseBodyGenres, Expandable = true,
            },
            new Ductus
            {
                Id = $"mode{modeNumber}_phrasebody_tenor_lower_neighbor_field",
                Name = $"Mode {modeNumber} PhraseBody (tenor lower-neighbor field)",
                ModeNumber = modeNumber, ModalFunction = ModalFunction.PhraseBody,
                Offsets = new[] { 0, -1, 0, +1, 0 }, Target = tenor,
                EvidenceClass = EvidenceClass.ScholarlyFunctional,
                GenreTags = _phraseBodyGenres, Expandable = true,
            },
            // DEFERRED: parametric ductus  modal_pole_transfer "[oldPole -> intermediate -> newPole]"
        };

        // Common-family Terminatio: descending_stepwise / simple_upper_step / lower_neighbor
        // plus the previously-deferred circumscriptive figure (upper neighbor → lower
        // neighbor → final). Circumscriptive is corpus_expected rather than source-attested,
        // which is fine in a playground — it adds a recognizable cadence shape that varies
        // the otherwise-uniform descending approach to the final.
        // reciting_tone_to_final_descent remains deferred because it is parametric.
        private static IReadOnlyList<Ductus> TerminatioCommonFamilies(int modeNumber, DiatonicPitch target) => new[]
        {
            TerminatioFamily(modeNumber, "descending_stepwise", target, new[] { +2, +1, 0 }, EvidenceClass.SourceAttested),
            TerminatioFamily(modeNumber, "simple_upper_step",   target, new[] { +1, 0 },     EvidenceClass.SourceAttested),
            TerminatioFamily(modeNumber, "lower_neighbor",      target, new[] { -1, 0 },     EvidenceClass.SourceAttested),
            TerminatioFamily(modeNumber, "circumscriptive",     target, new[] { +1, -1, 0 }, EvidenceClass.CorpusExpected),
            // DEFERRED: parametric ductus  reciting_tone_to_final_descent "[Tenor -> Final, modal-core path]"
        };

        private static Ductus TerminatioFamily(
            int modeNumber, string suffix, DiatonicPitch target, IReadOnlyList<int> offsets, EvidenceClass evidence) => new()
        {
            Id = $"mode{modeNumber}_terminatio_{suffix}",
            Name = $"Mode {modeNumber} Terminatio ({suffix.Replace('_', ' ')})",
            ModeNumber = modeNumber, ModalFunction = ModalFunction.Terminatio,
            Offsets = offsets, Target = target,
            EvidenceClass = evidence, GenreTags = _perModeGenres,
        };
    }
}
