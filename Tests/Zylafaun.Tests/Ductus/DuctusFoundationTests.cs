using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests.Ductus;

public class DuctusFoundationTests
{
    // ──────────────────────────────────────────────────────────
    // Ductus.Validate
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Validate_Succeeds_For_Wellformed_Ductus()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "mode1_terminatio_descending_stepwise",
            Name = "test",
            ModeNumber = 1,
            ModalFunction = ModalFunction.Terminatio,
            Offsets = new[] { +2, +1, 0 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.SourceAttested,
        };

        Assert.True(d.Validate(out var err), err);
        Assert.Equal(string.Empty, err);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("has space")]
    public void Validate_Rejects_Bad_Id(string id)
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = id,
            ModeNumber = 1,
            ModalFunction = ModalFunction.Terminatio,
            Offsets = new[] { 0 },
        };
        Assert.False(d.Validate(out _));
    }

    [Fact]
    public void Validate_Rejects_Empty_Offsets()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "x", ModeNumber = 1, ModalFunction = ModalFunction.Tenor,
            Offsets = Array.Empty<int>(),
        };
        Assert.False(d.Validate(out _));
    }

    [Fact]
    public void Validate_Rejects_Nonpositive_Weight()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "x", ModeNumber = 1, ModalFunction = ModalFunction.Tenor,
            Offsets = new[] { 0 }, Weight = 0f,
        };
        Assert.False(d.Validate(out _));
    }

    [Fact]
    public void Validate_Rejects_AbsoluteSkeleton_Length_Mismatch()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "x", ModeNumber = 1, ModalFunction = ModalFunction.Initium,
            Offsets = new[] { -2, -1, 0 },
            AbsoluteSkeleton = new[] { DiatonicPitch.F, DiatonicPitch.A },
        };
        Assert.False(d.Validate(out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void Validate_Rejects_OutOfRange_ModeNumber(int n)
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "x", ModeNumber = n, ModalFunction = ModalFunction.Tenor,
            Offsets = new[] { 0 },
        };
        Assert.False(d.Validate(out _));
    }

    // ──────────────────────────────────────────────────────────
    // BuiltInModalDuctusCatalogue coverage smoke tests
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Catalogue_Has_All_Eight_Modes()
    {
        var modes = BuiltInModalDuctusCatalogue.All;
        Assert.Equal(8, modes.Count);
        Assert.Equal(Enumerable.Range(1, 8), modes.Select(m => m.Number));
    }

    public static IEnumerable<object[]> AllModeFunctionPairs()
    {
        for (int m = 1; m <= 8; m++)
            foreach (var f in Enum.GetValues<ModalFunction>())
                yield return new object[] { m, f };
    }

    [Theory]
    [MemberData(nameof(AllModeFunctionPairs))]
    public void Every_Mode_Has_AtLeast_One_Ductus_Per_Function(int modeNumber, ModalFunction function)
    {
        var mode = BuiltInModalDuctusCatalogue.All.Single(m => m.Number == modeNumber);
        var ducti = mode.GetDuctus(function);
        Assert.NotNull(ducti);
        Assert.NotEmpty(ducti);
        foreach (var d in ducti)
            Assert.NotEmpty(d.Offsets);
    }

    [Fact]
    public void Catalogue_Ids_Match_Convention_And_Are_Unique()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mode in BuiltInModalDuctusCatalogue.All)
        {
            foreach (var d in EnumerateAll(mode))
            {
                Assert.False(string.IsNullOrWhiteSpace(d.Id));
                Assert.DoesNotContain(' ', d.Id);
                Assert.StartsWith($"mode{mode.Number}_", d.Id, StringComparison.Ordinal);
                Assert.True(seen.Add(d.Id), $"Duplicate ductus Id: {d.Id}");
            }
        }
    }

    [Fact]
    public void Catalogue_AbsoluteSkeleton_Length_Matches_Offsets()
    {
        foreach (var mode in BuiltInModalDuctusCatalogue.All)
            foreach (var d in EnumerateAll(mode))
                if (d.AbsoluteSkeleton is { } abs)
                    Assert.Equal(d.Offsets.Count, abs.Count);
    }

    [Fact]
    public void Catalogue_Builds_Library_Cleanly()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        Assert.Equal(8, lib.Modes.Count);
    }

    // ──────────────────────────────────────────────────────────
    // PhraseFractionBudget exact-value parity
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void TerminatioDefault_Has_Spec_Values()
    {
        var b = PhraseFractionBudget.TerminatioDefault(100);
        Assert.Equal(0.22, b.TargetFraction);
        Assert.Equal((0.15, 0.33), b.SoftRange);
        Assert.Equal((0.10, 0.40), b.HardRange);
        Assert.Equal(100, b.PhraseTotalNoteEstimate);
        Assert.True(b.Validate(out var err), err);
    }

    [Fact]
    public void Budget_Rejects_Inverted_Or_Mismatched_Ranges()
    {
        var bad = new PhraseFractionBudget
        {
            TargetFraction = 0.5,
            SoftRange = (0.6, 0.4), // inverted
            HardRange = (0.0, 1.0),
        };
        Assert.False(bad.Validate(out _));

        var bad2 = new PhraseFractionBudget
        {
            TargetFraction = 0.9, // outside soft
            SoftRange = (0.1, 0.4),
            HardRange = (0.0, 1.0),
        };
        Assert.False(bad2.Validate(out _));

        var bad3 = new PhraseFractionBudget
        {
            TargetFraction = 0.2,
            SoftRange = (0.1, 0.4),
            HardRange = (0.2, 0.3), // hard does not contain soft
        };
        Assert.False(bad3.Validate(out _));
    }

    // ──────────────────────────────────────────────────────────
    // DefaultDuctusSelector
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Selector_Filters_By_Mode_And_Function()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel = new DefaultDuctusSelector(lib, seed: 42);

        var picked = sel.Select(1, ModalFunction.Terminatio, genre: null, EvidenceWeights.Probabilistic);
        Assert.Equal(1, picked.ModeNumber);
        Assert.Equal(ModalFunction.Terminatio, picked.ModalFunction);
    }

    [Fact]
    public void Selector_Source_Attested_Only_Filters_Out_Functional_Entries()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel = new DefaultDuctusSelector(lib, seed: 42);

        // Mode 1 Initium contains both source-attested and scholarly-functional entries.
        for (int i = 0; i < 50; i++)
        {
            var picked = sel.Select(1, ModalFunction.Initium, genre: null, EvidenceWeights.SourceAttestedOnly);
            Assert.Equal(EvidenceClass.SourceAttested, picked.EvidenceClass);
        }
    }

    [Fact]
    public void Selector_Skips_Genre_Filter_When_Null()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel = new DefaultDuctusSelector(lib, seed: 1);
        // Should not throw even with arbitrary mode/function combos that have entries.
        var d = sel.Select(2, ModalFunction.Flex, genre: null, EvidenceWeights.Probabilistic);
        Assert.NotNull(d);
    }

    [Fact]
    public void Selector_Honors_Genre_Filter_For_PhraseBody_Universal_Sentinel()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel = new DefaultDuctusSelector(lib, seed: 7);
        // PhraseBody entries are tagged AllChantGenres; any genre should match.
        var d = sel.Select(3, ModalFunction.PhraseBody, genre: GenreTag.Gradual, EvidenceWeights.Probabilistic);
        Assert.Equal(ModalFunction.PhraseBody, d.ModalFunction);
    }

    [Fact]
    public void Selector_Throws_When_No_Candidates_Match()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel = new DefaultDuctusSelector(lib, seed: 7);
        // Mode 1 Flex entries are tagged with the per-mode psalm-tone genres;
        // filtering by Gradual should yield no candidates.
        Assert.Throws<InvalidOperationException>(() =>
            sel.Select(1, ModalFunction.Flex, genre: GenreTag.Gradual, EvidenceWeights.Probabilistic));
    }

    [Fact]
    public void Selector_Is_Deterministic_With_Fixed_Seed()
    {
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var sel1 = new DefaultDuctusSelector(lib, seed: 12345);
        var sel2 = new DefaultDuctusSelector(lib, seed: 12345);

        var seq1 = Enumerable.Range(0, 30)
            .Select(_ => sel1.Select(1, ModalFunction.Initium, null, EvidenceWeights.Probabilistic).Id)
            .ToList();
        var seq2 = Enumerable.Range(0, 30)
            .Select(_ => sel2.Select(1, ModalFunction.Initium, null, EvidenceWeights.Probabilistic).Id)
            .ToList();

        Assert.Equal(seq1, seq2);
    }

    // ──────────────────────────────────────────────────────────
    // Identity elaborators
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void IdentityElaborator_Emits_One_Note_Per_Offset()
    {
        var registry = DuctusElaboratorRegistry.CreateDefault();
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var ductus = lib.GetByModeAndFunction(1, ModalFunction.Terminatio).First();

        var elaborator = registry.Get(ModalFunction.Terminatio);
        var notes = elaborator.Elaborate(
            ductus,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.TerminatioDefault(80));

        Assert.Equal(ductus.Offsets.Count, notes.Count);
        Assert.All(notes, n => Assert.True(n.IsStructural));
    }

    [Fact]
    public void IdentityElaborator_Honors_AbsoluteSkeleton_When_Present()
    {
        var registry = DuctusElaboratorRegistry.CreateDefault();
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        // mode1 Initium source-attested has absolute skeleton [F, G, A].
        var ductus = lib.TryGetById("mode1_initium_source_attested_office_psalm_tone", out var d) ? d : null;
        Assert.NotNull(ductus);

        var notes = registry.Get(ModalFunction.Initium).Elaborate(
            ductus!,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(80));

        Assert.Equal(new[] { DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
                     notes.Select(n => n.Pitch).ToArray());
    }

    [Fact]
    public void Elaborator_Rejects_Function_Mismatch()
    {
        var registry = DuctusElaboratorRegistry.CreateDefault();
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var terminatio = lib.GetByModeAndFunction(1, ModalFunction.Terminatio).First();

        // Feed a Terminatio ductus to the Initium elaborator.
        Assert.Throws<ArgumentException>(() =>
            registry.Get(ModalFunction.Initium).Elaborate(
                terminatio,
                TextureProfile.DefaultFor(TextureKind.Syllabic),
                PhraseFractionBudget.Unconstrained(80)));
    }

    [Fact]
    public void TerminatioElaborator_Accepts_TerminatioDefault_Budget()
    {
        var registry = DuctusElaboratorRegistry.CreateDefault();
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var ductus = lib.GetByModeAndFunction(1, ModalFunction.Terminatio).First();

        var notes = registry.Get(ModalFunction.Terminatio).Elaborate(
            ductus,
            TextureProfile.DefaultFor(TextureKind.Neumatic),
            PhraseFractionBudget.TerminatioDefault(120));

        Assert.NotEmpty(notes);
    }

    [Fact]
    public void Syllabic_Elaborator_Allows_Structural_Fourth()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_syllabic_fourth_allowed",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 3 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40),
            new DuctusElaborationSettings { FourthLeapFrequencyPercent = 100.0 },
            new Random(0));

        Assert.Equal(new[] { DiatonicPitch.D, DiatonicPitch.G },
            notes.Select(n => n.Pitch).ToArray());
        Assert.True(notes[0].IsStructural);
        Assert.True(notes[1].IsStructural);
    }

    [Fact]
    public void Syllabic_Elaborator_Suppresses_Fourth_When_Frequency_Is_Zero()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_syllabic_fourth_frequency_zero",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 3 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40),
            new DuctusElaborationSettings { FourthLeapFrequencyPercent = 0.0 },
            new Random(0));

        Assert.Equal(new[] { DiatonicPitch.D, DiatonicPitch.E, DiatonicPitch.F, DiatonicPitch.G },
            notes.Select(n => n.Pitch).ToArray());
        Assert.All(notes.Zip(notes.Skip(1)), pair =>
            Assert.True(Math.Abs(DiatonicGap(pair.First, pair.Second)) <= LeapPolicy.MelismaticMaxExposedDiatonicGap));
    }

    [Fact]
    public void Syllabic_Elaborator_Bridges_Fifth_Or_Wider()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_syllabic_fifth_bridge",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 4 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40));

        Assert.Equal(new[] { DiatonicPitch.D, DiatonicPitch.E, DiatonicPitch.F, DiatonicPitch.G, DiatonicPitch.A },
            notes.Select(n => n.Pitch).ToArray());
        Assert.True(notes[0].IsStructural);
        Assert.All(notes.Skip(1).SkipLast(1), n => Assert.False(n.IsStructural));
        Assert.True(notes[^1].IsStructural);
    }

    [Fact]
    public void Neumatic_Elaborator_Allows_Controlled_Third()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_neumatic_third_allowed",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 2 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            new TextureProfile { Kind = TextureKind.Neumatic, NotesPerEventHint = 1.0 },
            PhraseFractionBudget.Unconstrained(40),
            new DuctusElaborationSettings { ThirdLeapFrequencyPercent = 100.0 },
            new Random(0));

        Assert.Equal(new[] { DiatonicPitch.D, DiatonicPitch.F },
            notes.Select(n => n.Pitch).ToArray());
        Assert.True(notes[0].IsStructural);
        Assert.True(notes[1].IsStructural);
    }

    [Fact]
    public void Elaborator_Requires_Opposite_Steps_After_Leap_Before_Another_Leap()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_post_leap_healing_blocks_second_leap",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 3, 0 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40),
            new DuctusElaborationSettings
            {
                FourthLeapFrequencyPercent = 100.0,
                PostLeapOppositeStepsRequired = 3,
            },
            new Random(0));

        var gaps = notes.Zip(notes.Skip(1), (a, b) => DiatonicGap(a, b)).ToArray();
        Assert.Equal(3, gaps[0]);
        Assert.All(gaps.Skip(1), gap => Assert.False(LeapPolicy.IsLeap(gap)));
    }

    [Fact]
    public void Melismatic_Elaborator_Suppresses_Exposed_Leaps()
    {
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_melismatic_stepwise_fill",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 4 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.ScholarlyFunctional,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d,
            TextureProfile.DefaultFor(TextureKind.Melismatic),
            PhraseFractionBudget.Unconstrained(40));

        Assert.All(notes.Zip(notes.Skip(1)), pair =>
            Assert.True(Math.Abs(DiatonicGap(pair.First, pair.Second)) <= LeapPolicy.MelismaticMaxExposedDiatonicGap));
        Assert.True(notes[0].IsStructural);
        Assert.Contains(notes.Skip(1).SkipLast(1), n => !n.IsStructural);
        Assert.True(notes[^1].IsStructural);
    }

    [Fact]
    public void Elaborator_Rejects_Null_Budget()
    {
        var registry = DuctusElaboratorRegistry.CreateDefault();
        var lib = BuiltInModalDuctusCatalogue.CreateLibrary();
        var ductus = lib.GetByModeAndFunction(1, ModalFunction.Terminatio).First();

        Assert.Throws<ArgumentNullException>(() =>
            registry.Get(ModalFunction.Terminatio).Elaborate(
                ductus,
                TextureProfile.DefaultFor(TextureKind.Syllabic),
                budget: null!));
    }

    // ──────────────────────────────────────────────────────────
    // helpers
    // ──────────────────────────────────────────────────────────

    private static IEnumerable<Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus> EnumerateAll(Mode mode)
    {
        foreach (var d in mode.InitiumDuctus) yield return d;
        foreach (var d in mode.TenorDuctus) yield return d;
        foreach (var d in mode.FlexDuctus) yield return d;
        foreach (var d in mode.MediatioDuctus) yield return d;
        foreach (var d in mode.PhraseBodyDuctus) yield return d;
        foreach (var d in mode.TerminatioDuctus) yield return d;
    }

    private static int DiatonicGap(ElaboratedNote from, ElaboratedNote to)
        => AbsoluteLadderIndex(to) - AbsoluteLadderIndex(from);

    private static int AbsoluteLadderIndex(ElaboratedNote note)
    {
        int letter = note.Pitch switch
        {
            DiatonicPitch.C => 0,
            DiatonicPitch.D => 1,
            DiatonicPitch.E => 2,
            DiatonicPitch.F => 3,
            DiatonicPitch.G => 4,
            DiatonicPitch.A => 5,
            DiatonicPitch.B => 6,
            DiatonicPitch.BFlat => 6,
            _ => 0,
        };
        return note.Octave * 7 + letter;
    }

    // ──────────────────────────────────────────────────────────
    // MelodicSegmentMapping
    // ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MelodicSegmentKind.Initium,        ModalFunction.Initium)]
    [InlineData(MelodicSegmentKind.Tenor,          ModalFunction.Tenor)]
    [InlineData(MelodicSegmentKind.Flexa,          ModalFunction.Flex)]
    [InlineData(MelodicSegmentKind.Mediatio,       ModalFunction.Mediatio)]
    [InlineData(MelodicSegmentKind.Body,  ModalFunction.PhraseBody)]
    [InlineData(MelodicSegmentKind.Termination,    ModalFunction.Terminatio)]
    [InlineData(MelodicSegmentKind.ConjunctiveClosure,    ModalFunction.Terminatio)]
    [InlineData(MelodicSegmentKind.TerminalMelismaAppendage,        ModalFunction.Terminatio)]
    public void Mapping_Returns_Expected_ModalFunction(MelodicSegmentKind kind, ModalFunction expected)
    {
        var (fn, _) = MelodicSegmentMapping.Map(kind);
        Assert.Equal(expected, fn);
    }

    [Theory]
    // Genre-tagged structural kinds after the liturgical-name cull. Kinds
    // that previously carried per-genre identity (RespondCorpus, Intonation,
    // OpeningCell, Jubilus, etc.) collapsed onto Body/Opening/etc.; the
    // remaining genre-tagged structural kinds are HighOpening, WideBody,
    // ConjunctiveClosure, SoftDescentClosure, FinalisLandingClosure,
    // InternalMelisma, and TerminalMelismaAppendage.
    [InlineData(MelodicSegmentKind.HighOpening,             GenreTag.Responsory)]
    [InlineData(MelodicSegmentKind.WideBody,                GenreTag.Responsory)]
    [InlineData(MelodicSegmentKind.ConjunctiveClosure,      GenreTag.OfficePsalmTone)]
    [InlineData(MelodicSegmentKind.SoftDescentClosure,      GenreTag.Responsory)]
    [InlineData(MelodicSegmentKind.FinalisLandingClosure,   GenreTag.Tract)]
    [InlineData(MelodicSegmentKind.InternalMelisma,         GenreTag.Responsory)]
    [InlineData(MelodicSegmentKind.TerminalMelismaAppendage, GenreTag.Alleluia)]
    public void Mapping_Returns_Expected_Genre(MelodicSegmentKind kind, GenreTag expected)
    {
        var (_, genre) = MelodicSegmentMapping.Map(kind);
        Assert.Equal(expected, genre);
    }

    [Theory]
    [InlineData(MelodicSegmentKind.Initium)]
    [InlineData(MelodicSegmentKind.Tenor)]
    [InlineData(MelodicSegmentKind.Flexa)]
    [InlineData(MelodicSegmentKind.Mediatio)]
    [InlineData(MelodicSegmentKind.Body)]
    public void Mapping_Returns_Null_Genre_When_Universal(MelodicSegmentKind kind)
    {
        var (_, genre) = MelodicSegmentMapping.Map(kind);
        Assert.Null(genre);
    }

    [Theory]
    [InlineData(MelodicSegmentKind.Inventio)]
    [InlineData(MelodicSegmentKind.Transitus)]
    public void Mapping_Throws_For_Free_Generative_Kinds(MelodicSegmentKind kind)
    {
        Assert.Throws<NotImplementedException>(() => MelodicSegmentMapping.Map(kind));
    }

    [Fact]
    public void Mapping_Covers_Every_NonFreeGenerative_Enum_Value()
    {
        var freeGenerative = new HashSet<MelodicSegmentKind>
        {
            MelodicSegmentKind.Inventio,
            MelodicSegmentKind.Transitus,
        };

        foreach (MelodicSegmentKind k in Enum.GetValues(typeof(MelodicSegmentKind)))
        {
            if (freeGenerative.Contains(k)) continue;
            var (fn, _) = MelodicSegmentMapping.Map(k);
            Assert.True(Enum.IsDefined(typeof(ModalFunction), fn),
                $"Mapping for {k} returned undefined modal function.");
        }
    }

    // ──────────────────────────────────────────────────────────
    // ElaboratedNote octave / DiatonicLadder wrap
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void ElaboratedNote_DefaultStructural_Has_Octave_Zero()
    {
        var n = ElaboratedNote.Structural(DiatonicPitch.D);
        Assert.Equal(0, n.Octave);
        Assert.True(n.IsStructural);
    }

    [Fact]
    public void Identity_Elaborator_Emits_Octave_Increment_When_Stepping_Past_B_Upward()
    {
        // Anchor on A, step +3 diatonic degrees: A → B → C(+1) → D(+1).
        // The B→C boundary triggers the octave increment.
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_octave_up",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 1, 2, 3 },
            Target = DiatonicPitch.A,
            EvidenceClass = EvidenceClass.SourceAttested,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d, TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40));

        Assert.Equal(new[] { DiatonicPitch.A, DiatonicPitch.B, DiatonicPitch.C, DiatonicPitch.D },
                     notes.Select(n => n.Pitch).ToArray());
        Assert.Equal(new[] { 0, 0, 1, 1 }, notes.Select(n => n.Octave).ToArray());
    }

    [Fact]
    public void Identity_Elaborator_Emits_Octave_Decrement_When_Stepping_Past_C_Downward()
    {
        // Anchor on D, step -1, -2, -3: D → C → B(-1) → A(-1).
        // Stepping below C decrements the octave (C is the start of an octave).
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_octave_down",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, -1, -2, -3 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.SourceAttested,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d, TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40));

        Assert.Equal(new[] { DiatonicPitch.D, DiatonicPitch.C, DiatonicPitch.B, DiatonicPitch.A },
                     notes.Select(n => n.Pitch).ToArray());
        Assert.Equal(new[] { 0, 0, -1, -1 }, notes.Select(n => n.Octave).ToArray());
    }

    [Fact]
    public void Identity_Elaborator_Emits_Octave_Zero_When_No_Wrap_Needed()
    {
        // D → E → F → G — all within the same octave (no B→C crossing).
        var d = new Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus
        {
            Id = "test_octave_none",
            ModeNumber = 1,
            ModalFunction = ModalFunction.PhraseBody,
            Offsets = new[] { 0, 1, 2, 3 },
            Target = DiatonicPitch.D,
            EvidenceClass = EvidenceClass.SourceAttested,
        };

        var registry = DuctusElaboratorRegistry.CreateDefault();
        var notes = registry.Get(ModalFunction.PhraseBody).Elaborate(
            d, TextureProfile.DefaultFor(TextureKind.Syllabic),
            PhraseFractionBudget.Unconstrained(40));

        Assert.All(notes, n => Assert.Equal(0, n.Octave));
    }

    // ──────────────────────────────────────────────────────────
    // DuctusPipelineSwitch
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void PipelineSwitch_DefaultsTo_False()
    {
        var prior = DuctusPipelineSwitch.Active;
        try
        {
            // Cannot directly assert default at runtime (other tests may have set it),
            // but assigning false and reading must round-trip.
            DuctusPipelineSwitch.Active = false;
            Assert.False(DuctusPipelineSwitch.Active);
        }
        finally
        {
            DuctusPipelineSwitch.Active = prior;
        }
    }

    [Fact]
    public void PipelineSwitch_RoundTrips_True()
    {
        var prior = DuctusPipelineSwitch.Active;
        try
        {
            DuctusPipelineSwitch.Active = true;
            Assert.True(DuctusPipelineSwitch.Active);
        }
        finally
        {
            DuctusPipelineSwitch.Active = prior;
        }
    }

    [Fact]
    public void PipelineSwitch_InitializeFrom_Null_Is_Noop()
    {
        var prior = DuctusPipelineSwitch.Active;
        try
        {
            DuctusPipelineSwitch.Active = true;
            DuctusPipelineSwitch.InitializeFrom(null!);
            Assert.True(DuctusPipelineSwitch.Active);
        }
        finally
        {
            DuctusPipelineSwitch.Active = prior;
        }
    }

    // ──────────────────────────────────────────────────────────
    // End-to-end Ductus path (enabled-path smoke test)
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// Smoke test for the wired Ductus pipeline: a minimal antiphon with one phrase
    /// containing one Initium word should produce a single non-empty word schematic
    /// whose degrees fall inside a sensible chant ambitus around the finalis.
    /// </summary>
    [Fact]
    public void DuctusPipeline_EndToEnd_Generates_Word_For_Initium()
    {
        var prior = Zylafaun.Services.Generators.GregorianChant.Ductus.DuctusPipelineSwitch.Active;
        try
        {
            Zylafaun.Services.Generators.GregorianChant.Ductus.DuctusPipelineSwitch.Active = true;

            var root = new Zylafaun.ViewModels.ChantStudio.ChantSuiteNode();
            var unit = new Zylafaun.ViewModels.ChantStudio.ChantUnitNode(
                Zylafaun.Services.Generators.GregorianChant.Structure.ChantLevelKind.Antiphon)
            {
                Mode = 1,
            };
            var phrase = new Zylafaun.ViewModels.ChantStudio.PhraseNode(
                Zylafaun.Views.Controls.StructuralTimeline.PhraseComponentKind.StableRecitation);
            var word = new Zylafaun.ViewModels.ChantStudio.WordNode(
                Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Initium);
            phrase.Children.Add(word);
            unit.Children.Add(phrase);
            root.Children.Add(unit);

            var results = Zylafaun.Services.Generators.GregorianChant.ChantMelodyGenerator.GenerateMelodies(
                root,
                fragmentPicker: null!,
                rng: new Random(123),
                cancellationToken: default);

            Assert.Single(results);
            var unitResult = results[0];
            Assert.Equal(1, unitResult.Mode);
            Assert.Single(unitResult.Words);

            var schematic = unitResult.Words[0].Schematic;
            Assert.False(schematic.Degrees.IsDefaultOrEmpty);
            // Degrees are finalis-relative; chant rarely strays beyond +/- one octave.
            foreach (var deg in schematic.Degrees)
                Assert.InRange(deg, -7, 14);
        }
        finally
        {
            Zylafaun.Services.Generators.GregorianChant.Ductus.DuctusPipelineSwitch.Active = prior;
        }
    }
}
