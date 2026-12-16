using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

public class VolpianoIndexMapServiceTests
{
    private static CantusAnnotatedMelodyEntry MakeEntry(string melodyId, string raw)
    {
        var pitches = CantusPitchExtractor.ExpandToPitchIndices(raw).ToImmutableArray();
        return new CantusAnnotatedMelodyEntry(
            melodyId,
            Mode: 1,
            Raw: raw,
            Pitches: pitches,
            Segments: ImmutableArray<CantusFunctionalSegment>.Empty);
    }

    [Fact]
    public void Convert_NonEmptyRange_IncludesLeadingDashRun()
    {
        // raw: "1--def-gha--jkl"
        //  idx: 0123456789012345 6 (length 15)
        //  pitches: d(3) e(4) f(5) g(7) h(8) a(9) j(12) k(13) l(14)
        // Range covers g h a => pitch indices [3, 6).
        // Leading dash run before 'g' starts at index 6 ('-'), so char range = [6, 10).
        const string raw = "1--def-gha--jkl";
        var entry = MakeEntry("mel-1", raw);
        var svc = new VolpianoIndexMapService();

        var charRange = svc.Convert(entry, new PitchIndexRange(3, 6));

        Assert.Equal(6, charRange.StartIndex); // includes single leading dash
        Assert.Equal(10, charRange.EndIndex);  // one past 'a' at index 9, dashes after EXCLUDED
        Assert.Equal("-gha", raw.Substring(charRange.StartIndex, charRange.Length));
    }

    [Fact]
    public void Convert_NonEmptyRange_ExcludesTrailingDashes()
    {
        const string raw = "1--def-gha--jkl";
        var entry = MakeEntry("mel-2", raw);
        var svc = new VolpianoIndexMapService();

        // Range covers 'd e f' => pitch indices [0, 3). After 'f' there is a '-' at index 6
        // which must NOT be included; leading dashes (none — clef clamp) must not extend back.
        var charRange = svc.Convert(entry, new PitchIndexRange(0, 3));

        Assert.Equal(3, charRange.StartIndex); // clamped to GetContentStart -> 3
        Assert.Equal(6, charRange.EndIndex);   // one past 'f' at index 5
        Assert.Equal("def", raw.Substring(charRange.StartIndex, charRange.Length));
    }

    [Fact]
    public void Convert_DoesNotCrossClefBoundary()
    {
        // First pitch sits immediately after the clef. The back-walk must NOT consume
        // the dashes that are part of the clef "1--".
        const string raw = "1--def";
        var entry = MakeEntry("mel-3", raw);
        var svc = new VolpianoIndexMapService();

        var charRange = svc.Convert(entry, new PitchIndexRange(0, 1));

        Assert.Equal(3, charRange.StartIndex); // not 1 or 2
        Assert.Equal(4, charRange.EndIndex);
        Assert.Equal("d", raw.Substring(charRange.StartIndex, charRange.Length));
    }

    [Fact]
    public void Convert_EmptyRange_CollapsesToCharPositionOfStart()
    {
        const string raw = "1--def-gha";
        var entry = MakeEntry("mel-4", raw);
        var svc = new VolpianoIndexMapService();

        var charRange = svc.Convert(entry, new PitchIndexRange(3, 3));

        Assert.Equal(0, charRange.Length);
        // Pitch index 3 is 'g'; its leading dash run starts at char index 6,
        // which is the canonical "start of the pitch's region".
        Assert.Equal(6, charRange.StartIndex);
        Assert.Equal(6, charRange.EndIndex);
    }

    [Fact]
    public void Convert_EmptyRangeAtEnd_CollapsesToRawLength()
    {
        const string raw = "1--def";
        var entry = MakeEntry("mel-5", raw);
        var svc = new VolpianoIndexMapService();

        // Pitch count is 3; an empty range at index 3 (one past last) collapses to raw.Length.
        var charRange = svc.Convert(entry, new PitchIndexRange(3, 3));

        Assert.Equal(raw.Length, charRange.StartIndex);
        Assert.Equal(raw.Length, charRange.EndIndex);
    }

    [Fact]
    public void TryConvert_OutOfBounds_ReturnsFalse()
    {
        const string raw = "1--def";
        var entry = MakeEntry("mel-6", raw);
        var svc = new VolpianoIndexMapService();

        Assert.False(svc.TryConvert(entry, new PitchIndexRange(0, 99), out _));
        Assert.False(svc.TryConvert(entry, new PitchIndexRange(-1, 2), out _));
    }

    [Fact]
    public void GetPitchToCharSpanMap_IsCachedPerMelodyId()
    {
        const string raw = "1--def-gha";
        var entry1 = MakeEntry("same-id", raw);
        var entry2 = MakeEntry("same-id", raw);
        var svc = new VolpianoIndexMapService();

        var map1 = svc.GetPitchToCharSpanMap(entry1);
        var map2 = svc.GetPitchToCharSpanMap(entry2);

        // Same instance => cache hit returned the same ImmutableArray<int> backing array.
        Assert.True(map1.Equals(map2));
    }

    [Fact]
    public void Instance_IsSharedSingleton()
    {
        Assert.NotNull(VolpianoIndexMapService.Instance);
        Assert.Same(VolpianoIndexMapService.Instance, VolpianoIndexMapService.Instance);
    }

    [Fact]
    public void Convert_MultiFragmentRoundTrip_LeadingDashesGoToFollowingFragment()
    {
        // Two adjacent fragments: [0,3) "def" and [3,6) "gha".
        // Per decision 7, the leading dash run "-" before 'g' belongs to the SECOND fragment.
        const string raw = "1--def-gha--jkl";
        var entry = MakeEntry("mel-7", raw);
        var svc = new VolpianoIndexMapService();

        var first = svc.Convert(entry, new PitchIndexRange(0, 3));
        var second = svc.Convert(entry, new PitchIndexRange(3, 6));

        // First ends at 'f'+1 = 6; second begins at the leading dash = 6. Adjacent, no overlap.
        Assert.Equal(first.EndIndex, second.StartIndex);
        Assert.Equal("def", raw.Substring(first.StartIndex, first.Length));
        Assert.Equal("-gha", raw.Substring(second.StartIndex, second.Length));
    }
}
