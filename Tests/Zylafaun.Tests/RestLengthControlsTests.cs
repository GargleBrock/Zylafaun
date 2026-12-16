using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for the ISS-073 rest-length domain types: <see cref="RestLengthControls"/>,
/// the sparse <see cref="RestLengthOverrides"/> bag, and the suite→unit cascade. Pure value
/// types — the graded breathing hierarchy (comma &lt; phrase-end &lt; verse-end).
/// </summary>
public class RestLengthControlsTests
{
    private const ulong Sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private const ulong Quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
    private const ulong Half = ChrononTime.CHRONONS_PER_HALF_NOTE;
    private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    [Fact]
    public void Default_RestsAsBefore_TheBreathMarkASixteenth()
    {
        var d = RestLengthControls.Default;
        Assert.Equal(Quarter, d.ChantUnit);          // legacy DefaultInterChantRestChronons
        Assert.Equal(Eighth, d.PhraseFinalCadence);  // the single hardcoded terminator
        Assert.Equal(Eighth, d.PhraseMedialCadence);
        Assert.Equal(Sixteenth, d.PhraseSubordinate); // D468: the breath mark's length
    }

    [Fact]
    public void Indexer_ReturnsEachLevel()
    {
        var d = new RestLengthControls(Whole, Half, Quarter, Eighth);
        Assert.Equal(Whole, d[RestLevel.ChantUnit]);
        Assert.Equal(Half, d[RestLevel.PhraseFinalCadence]);
        Assert.Equal(Quarter, d[RestLevel.PhraseMedialCadence]);
        Assert.Equal(Eighth, d[RestLevel.PhraseSubordinate]);
    }

    [Fact]
    public void With_ReplacesOnlyTheNamedLevel()
    {
        var d = RestLengthControls.Default.With(RestLevel.ChantUnit, Whole);
        Assert.Equal(Whole, d.ChantUnit);
        Assert.Equal(Eighth, d.PhraseFinalCadence);
    }

    [Fact]
    public void Overrides_IsEmpty_WhenAllNull()
    {
        Assert.True(new RestLengthOverrides().IsEmpty);
        Assert.False(new RestLengthOverrides { ChantUnit = Whole }.IsEmpty);
    }

    [Fact]
    public void Resolve_NullOrEmpty_ReturnsSameInstance()
    {
        var suite = RestLengthControls.Default;
        Assert.Same(suite, suite.Resolve(null));
        Assert.Same(suite, suite.Resolve(new RestLengthOverrides()));
    }

    [Fact]
    public void Resolve_AppliesOnlySpecifiedLevels()
    {
        var suite = RestLengthControls.Default;
        var resolved = suite.Resolve(new RestLengthOverrides
        {
            ChantUnit = Whole,
            PhraseFinalCadence = Half,
        });

        Assert.Equal(Whole, resolved.ChantUnit);           // overridden
        Assert.Equal(Half, resolved.PhraseFinalCadence);   // overridden
        Assert.Equal(Eighth, resolved.PhraseMedialCadence); // inherited
        Assert.Equal(Sixteenth, resolved.PhraseSubordinate); // inherited
    }

    [Fact]
    public void Cascade_UnitWinsOverSuite()
    {
        var suite = new RestLengthControls(Quarter, Eighth, Eighth, Eighth);
        var unit = new RestLengthOverrides { ChantUnit = Whole };
        var resolved = RestLengthControls.Cascade(suite, unit);

        Assert.Equal(Whole, resolved.ChantUnit);        // unit override wins
        Assert.Equal(Eighth, resolved.PhraseSubordinate); // suite value where unit is silent
    }

    [Fact]
    public void Clamped_FloorsEachRestAtAnEighth_AndTheBreathMarkAtASixteenth()
    {
        var d = new RestLengthControls(0, 1, Eighth, Whole).Clamped();
        Assert.Equal(Eighth, d.ChantUnit);
        Assert.Equal(Eighth, d.PhraseFinalCadence);
        Assert.Equal(Eighth, d.PhraseMedialCadence);
        Assert.Equal(Whole, d.PhraseSubordinate);
        Assert.Equal(Sixteenth, new RestLengthControls(Quarter, Eighth, Eighth, 1).Clamped().PhraseSubordinate);
    }

    [Fact]
    public void ABreathMarkLengthSavedWhileTheRowChangedNoNote_IsNotRead()
    {
        // D468: the row's value is saved as "BreathMark"; an older file's "PhraseSubordinate"
        // (an eighth, stored while the row changed no note) is not read, and the mark starts
        // at a sixteenth.
        var old = JsonSerializer.Deserialize<RestLengthControls>(
            $"{{\"ChantUnit\":{Quarter},\"PhraseFinalCadence\":{Eighth},\"PhraseMedialCadence\":{Eighth},\"PhraseSubordinate\":{Eighth}}}")!;
        Assert.Equal(Sixteenth, old.PhraseSubordinate);
        Assert.Equal(Eighth, old.PhraseFinalCadence);
        var oldBag = JsonSerializer.Deserialize<RestLengthOverrides>($"{{\"PhraseSubordinate\":{Eighth}}}")!;
        Assert.Null(oldBag.PhraseSubordinate);

        string json = JsonSerializer.Serialize(new RestLengthControls(Quarter, Eighth, Eighth, Quarter));
        Assert.Contains("\"BreathMark\"", json);
        Assert.Equal(Quarter, JsonSerializer.Deserialize<RestLengthControls>(json)!.PhraseSubordinate);
        Assert.Contains("\"BreathMark\"", JsonSerializer.Serialize(new RestLengthOverrides { PhraseSubordinate = Eighth }));
    }

    [Fact]
    public void Controls_JsonRoundTrips()
    {
        var original = new RestLengthControls(Whole, Half, Quarter, Eighth);
        var json = JsonSerializer.Serialize(original);
        var restored = JsonSerializer.Deserialize<RestLengthControls>(json);
        Assert.Equal(original, restored);
    }

    [Fact]
    public void Overrides_JsonRoundTrips_AndOmitsIsEmpty()
    {
        var original = new RestLengthOverrides { ChantUnit = Whole, PhraseMedialCadence = Quarter };
        var json = JsonSerializer.Serialize(original);
        Assert.DoesNotContain("IsEmpty", json); // [JsonIgnore]
        var restored = JsonSerializer.Deserialize<RestLengthOverrides>(json);
        Assert.Equal(original, restored);
    }
}
