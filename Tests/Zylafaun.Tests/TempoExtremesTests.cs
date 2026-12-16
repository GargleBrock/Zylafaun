using System;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

/// <summary>
/// D443 seventh amendment (his words 2026-11-11: "the accelerandos and ritardandos are not
/// extreme enough. We need to be able to set them so that they are rather extreme. For example,
/// an accelerando at the beginning of a word or fragment may have to lengthen its first notes in
/// order for the notes at the end of the accelerando (when it's set to its extreme) to be half
/// the length of the notes assigned to its beginning"). Both are measured as they sound: at full
/// Urgency an accelerando's first note is the Top Speed times its fastest note, its first notes
/// lengthened where needed; at full Thesis Ritardando the cadence note is the Ritardando Depth
/// times the slowing's first note.
/// </summary>
public class TempoExtremesTests
{
    private const ulong T32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

    private static ulong[] In(ulong unit, params int[] values) => values.Select(v => (ulong)v * unit).ToArray();
    private static ChantNoteFlags[] Plain(int count) => Enumerable.Repeat(ChantNoteFlags.StartOfNeume, count).ToArray();
    private static ChantNoteFlags[] CadenceLast(int count)
    {
        var flags = Plain(count);
        flags[^1] |= ChantNoteFlags.CadenceFinal;
        return flags;
    }
    private static CadenceApproachSlowing.ArsisStrengths Full(double topSpeed = 2.0)
        => new(1.0, 1.0) { Shape = ArsisShapeSettings.Default with { TopSpeed = topSpeed } };

    [Theory]
    [InlineData(2.0)]
    [InlineData(3.0)]
    [InlineData(4.0)]
    public void At_full_thesis_the_cadence_note_is_the_depth_times_the_slowings_first_note(double depth)
    {
        var d = In(T32, 16, 16, 16, 16, 16, 16, 16, 16, 16);
        CadenceApproachSlowing.Apply(d, CadenceLast(9), T32, thesis: 1.0, depth: depth);
        Assert.True(d[^1] >= depth * d[0] - T32, $"{d[^1] / T32} against {d[0] / T32}");
        for (int i = 1; i < d.Length; i++) Assert.True(d[i] >= d[i - 1]);
    }

    [Fact]
    public void A_line_the_rhythm_drew_falling_into_the_cadence_still_slows_to_the_depth()
    {
        var d = In(T32, 24, 22, 20, 18, 16, 14, 12, 10, 8);
        CadenceApproachSlowing.Apply(d, CadenceLast(9), T32, thesis: 1.0);
        Assert.True(d[^1] >= 2 * d[0], $"{d[^1] / T32} against {d[0] / T32}");
    }

    [Fact]
    public void The_depth_is_kept_with_the_breath_and_starts_at_twice()
    {
        Assert.Equal(2.0, ArsisThesisControls.Neutral.RitardandoDepthValue);
        var breath = ArsisThesisControls.Neutral with { RitardandoDepth = 3.5 };
        var reloaded = JsonSerializer.Deserialize<ArsisThesisControls>(JsonSerializer.Serialize(breath))!;
        Assert.Equal(3.5, reloaded.RitardandoDepthValue);
        Assert.Equal(4.0, (breath with { RitardandoDepth = 9.0 }).RitardandoDepthValue);
        Assert.Equal(3.5, CadenceApproachSlowing.ArsisStrengthsFromBreath(breath).RitardandoDepth);
    }

    [Theory]
    [InlineData(2.0)]
    [InlineData(4.0)]
    public void At_full_urgency_a_recitations_first_note_is_the_top_speed_times_its_fastest(double topSpeed)
    {
        int[] pitches = { 69, 69, 69, 69, 69, 69, 69 };
        var d = In(T32, 16, 16, 16, 16, 16, 16, 16);
        CadenceApproachSlowing.Arsis(d, pitches, Plain(7), null, 1.0, Full(topSpeed), T32);
        Assert.True(d[0] >= topSpeed * d.Skip(1).Min() - T32, $"[{string.Join(",", d.Select(x => x / T32))}]");
    }

    [Fact]
    public void Where_the_rhythm_drew_the_initium_short_its_first_notes_are_lengthened()
    {
        // An initium of eighths (in 32nds: 4) rising to a recitation drawn in quarters.
        int[] pitches = { 62, 65, 69, 69, 69, 69, 69 };
        var drawn = In(T32, 4, 4, 16, 16, 16, 16, 16);
        var d = (ulong[])drawn.Clone();
        CadenceApproachSlowing.Arsis(d, pitches, Plain(7), null, 1.0, Full(), T32);
        Assert.True(d[0] > drawn[0]);
        Assert.True(d[0] >= 2 * d.Skip(1).Min() - T32, $"[{string.Join(",", d.Select(x => x / T32))}]");
    }

    [Fact]
    public void On_the_eighth_grid_a_recitation_of_eighths_lengthens_its_first_notes_instead()
    {
        // Pseudo-metric: an eighth cannot quicken, so the beginning grows to a quarter.
        int[] pitches = { 69, 69, 69, 69, 69, 69 };
        var d = In(Eighth, 1, 1, 1, 1, 1, 1);
        CadenceApproachSlowing.Arsis(d, pitches, Plain(6), null, 1.0, Full(), Eighth);
        Assert.Equal(2 * Eighth, d[0]);
        Assert.Equal(Eighth, d.Skip(1).Min());
    }

    [Fact]
    public void A_melismas_rise_at_full_strength_halves_from_its_first_note()
    {
        int[] pitches = { 60, 62, 64, 65, 67, 65, 64, 62 };
        var d = In(T32, 16, 16, 16, 16, 16, 16, 16, 16);
        var melisma = Enumerable.Repeat(true, 8).ToArray();
        CadenceApproachSlowing.Arsis(d, pitches, Plain(8), melisma, 1.0, Full(), T32);
        Assert.True(d[0] >= 2 * d.Take(5).Skip(1).Min() - T32, $"[{string.Join(",", d.Select(x => x / T32))}]");
    }

    [Fact]
    public void Where_the_quickening_falls_in_a_cadence_approach_only_the_notes_before_it_lengthen()
    {
        // A recitation whose last notes lie in the approach to the cadence: they keep their
        // lengths (the approach never gets shorter); the first note lengthens to twice the
        // approach's first note.
        int[] pitches = { 69, 69, 69, 69, 69, 69, 69, 69, 69, 69, 67, 65 };
        var flags = CadenceLast(12);
        var drawn = In(T32, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16);
        var d = (ulong[])drawn.Clone();
        CadenceApproachSlowing.Arsis(d, pitches, flags, null, 1.0, Full(), T32);
        Assert.False(CadenceApproachSlowing.HasShorterApproachNote(d, flags));
        Assert.True(d[0] >= 2 * d.Min() - T32, $"[{string.Join(",", d.Select(x => x / T32))}]");
        for (int i = 12 - 1 - CadenceApproachSlowing.NotesBeforeCadence; i < 12; i++)
            Assert.Equal(drawn[i], d[i]);
    }

    [Fact]
    public void Less_urgency_a_gentler_accelerando()
    {
        int[] pitches = { 69, 69, 69, 69, 69, 69, 69 };
        var d = In(T32, 16, 16, 16, 16, 16, 16, 16);
        CadenceApproachSlowing.Arsis(d, pitches, Plain(7), null, 0.5, Full(), T32);
        double ratio = (double)d[0] / d.Skip(1).Min();
        Assert.InRange(ratio, 1.2, 1.5);   // a quarter's quickening: 1/(1 − 0.25) ≈ 1.33
    }
}
