using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D235(1)/D236(4): stored corpus color travels from a carrier through the
/// realization chain to the segment result, and dies exactly where the note it
/// described dies — a changed degree value, a whole-word replacement, a length
/// desync.
/// </summary>
public class StoredColorThreadingTests : IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    // ── the maintenance rule (shared extension) ──────────────────────────

    [Fact]
    public void MaintainedAcross_UnchangedLine_KeepsTheArray()
    {
        ImmutableArray<int> line = [2, 3, 4, 5, 4];
        ImmutableArray<StoredFlatClass> classes =
            [default, default, StoredFlatClass.MarkedFlat, default, StoredFlatClass.Undecided];
        var kept = classes.MaintainedAcross(line, line);
        Assert.Equal(classes, kept);
    }

    [Fact]
    public void MaintainedAcross_ChangedValue_DropsThatNoteToNone()
    {
        ImmutableArray<int> born = [2, 3, 4, 5, 4];
        ImmutableArray<int> edited = [2, 3, 4, 5, 0]; // last note snapped
        ImmutableArray<StoredFlatClass> classes =
            [default, default, StoredFlatClass.MarkedFlat, default, StoredFlatClass.InferredFlat];
        var kept = classes.MaintainedAcross(born, edited);
        Assert.Equal(StoredFlatClass.MarkedFlat, kept[2]); // untouched note keeps its color
        Assert.Equal(StoredFlatClass.None, kept[4]);       // changed note is no longer the corpus note
    }

    [Fact]
    public void MaintainedAcross_LengthMismatch_DropsEverything()
    {
        ImmutableArray<int> born = [2, 3, 4];
        ImmutableArray<int> grown = [2, 3, 4, 3];
        ImmutableArray<StoredFlatClass> classes =
            [default, default, StoredFlatClass.MarkedFlat];
        Assert.True(classes.MaintainedAcross(born, grown).IsEmpty);
    }

    // ── the per-entry class array (the carriers' source) ─────────────────

    [Fact]
    public void ClassesOf_MarksInferredAndUndecided_ByNoteIndex()
    {
        // "1--ij--j---7---j": three B notes (j). The flat governs its staff line
        // (D575): indices 0 and 1 are MarkedFlat; index 2 stands on the next
        // staff line (after the 7) — unmarked, no figure speaks for it (no F
        // anywhere, no neighbor), mode-1 prior alone is Contextual → Undecided,
        // which is NOT B-natural.
        var entry = CantusMelodyParser.Parse("test-classes", 1, "1--ij--j---7---j", "test");
        var classes = FlatColorMeasurement.ClassesOf(entry);

        Assert.Equal(entry.RelativeSteps.Length, classes.Length);
        Assert.Equal(StoredFlatClass.MarkedFlat, classes[0]);
        Assert.Equal(StoredFlatClass.MarkedFlat, classes[1]);
        Assert.Equal(StoredFlatClass.Undecided, classes[2]);
    }

    [Fact]
    public void ClassesOf_NonBNotes_AreNone()
    {
        // "1--f--g--j": F, G, then a B — only the B takes a color class.
        var entry = CantusMelodyParser.Parse("test-nonb", 1, "1--f--g--j", "test");
        var classes = FlatColorMeasurement.ClassesOf(entry);

        Assert.Equal(StoredFlatClass.None, classes[0]);
        Assert.Equal(StoredFlatClass.None, classes[1]);
        Assert.NotEqual(StoredFlatClass.None, classes[2]);
    }

    // ── carrier → realization → result ───────────────────────────────────

    private sealed class FixedSource(CentoFragment fragment) : ICentoFragmentSource
    {
        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            if (fragment.Mode == mode && fragment.Kind == kind)
                yield return fragment;
        }
    }

    private static MelodicSegmentRequest CentonizeRequest(
        MelodicSegmentKind kind, int mode, CentoFragment fragment) => new()
    {
        SegmentKind = kind,
        Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
        Mode = mode,
        FinalisMidi = 64,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Centonize,
        TargetDegreeCount = fragment.Degrees.Length,
        Rng = new Random(7),
        FragmentPicker = new CentoFragmentPicker(new FixedSource(fragment)),
    };

    private static CentoFragment ColoredFragment(
        MelodicSegmentKind kind, int mode,
        ImmutableArray<int> degrees, ImmutableArray<StoredFlatClass> classes) => new(
        Mode: mode,
        Kind: MelodicSegmentBehaviorRegistry.ForKind(kind).FunctionalKind,
        Id: "test_colored",
        Label: "test_colored",
        Degrees: degrees,
        Volpiano: string.Empty,
        LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
        SourceMelodyId: "test",
        SourcePitchRange: default,
        FlatClasses: classes);

    [Fact]
    public void FragmentColor_ReachesTheSegmentResult()
    {
        // Mode 4 (E finalis): G(2) A(3) B(4) C(5) B(4) — grammatically clean
        // (no tritone frame, no mirror), so the fragment ships unchanged and
        // its stored color must ride into the result untouched.
        ImmutableArray<int> degrees = [2, 3, 4, 5, 4];
        ImmutableArray<StoredFlatClass> classes =
            [default, default, StoredFlatClass.MarkedFlat, default, StoredFlatClass.Undecided];
        const MelodicSegmentKind kind = MelodicSegmentKind.Body;
        var request = CentonizeRequest(kind, 4, ColoredFragment(kind, 4, degrees, classes));

        var result = MelodicSegmentBehaviorDispatcher.Resolve(kind).Generate(request);

        Assert.Equal(degrees, result.Degrees);
        Assert.Equal(classes, result.FlatClasses);
    }

    [Fact]
    public void WalkerOutput_CarriesNoStoredColor()
    {
        const MelodicSegmentKind kind = MelodicSegmentKind.Body;
        var request = new MelodicSegmentRequest
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = 4,
            FinalisMidi = 64,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            TargetDegreeCount = 6,
            Rng = new Random(3),
        };

        var result = MelodicSegmentBehaviorDispatcher.Resolve(kind).Generate(request);

        Assert.False(result.Degrees.IsDefaultOrEmpty);
        Assert.True(result.FlatClasses.IsEmpty);
    }
}
