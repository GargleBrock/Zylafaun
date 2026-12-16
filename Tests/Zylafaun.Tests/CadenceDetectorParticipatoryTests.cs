using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests;

/// <summary>
/// Tests covering the participatory cadence list on <see cref="CadenceDetectionTable"/>.
/// Participatory patterns are anchored to the actual landing pitch of the candidate
/// terminal (not a fixed modal degree), and the list is empty by default so the
/// allocator's hardcoded fallback rule remains in effect unless the user supplies one.
/// </summary>
public class CadenceDetectorParticipatoryTests
{
    private const int FinalisD = 62; // Mode 1 finalis = D4

    private static TimedPitchEntry Note(int midi, ulong start = 0, ulong dur = 480)
        => new(midi, start, dur, AccentWeight: 1.0, TargetChannel: 0);

    [Fact]
    public void ParticipatoryCadences_DefaultIsEmpty()
    {
        var table = new CadenceDetectionTable();
        Assert.True(table.ParticipatoryCadences.IsDefaultOrEmpty,
            "ParticipatoryCadences must default to empty so the hardcoded fallback rule applies.");
    }

    [Fact]
    public void Detect_WithEmptyParticipatory_ReturnsNoMatchOnNonStructuralLanding()
    {
        // Mode 1 cadence-eligible degrees: 0 (D), 2 (F), 3 (G), 4 (A).
        // Land on E (degree 1) — a non-structural participatory tone in default detection.
        // Approach: F (degree 2) → E (degree 1).
        var entries = new List<TimedPitchEntry>
        {
            Note(FinalisD + 3), // F (semitone 3, degree 2)
            Note(FinalisD + 2)  // E (semitone 2, degree 1) — landing
        };

        var contract = ModalContract.Get(1);
        var table = CadenceDetectionTable.CreateDefault(); // Empty participatory list

        var result = CadenceDetector.Detect(entries, endIndex: 1, contract, FinalisD, table);

        Assert.False(result.Detected,
            "With empty participatory list, a non-structural landing must not register as a cadence.");
    }

    [Fact]
    public void Detect_WithParticipatoryPattern_AnchorsToActualLandingPitch()
    {
        // Land on E (degree 1) — participatory tone in mode 1.
        // Pattern [1, 0] anchored to landing pitch becomes absolute degrees [2, 1]:
        // approach F (degree 2) → E (degree 1).
        var entries = new List<TimedPitchEntry>
        {
            Note(FinalisD + 5), // G (filler, ignored by 2-note pattern)
            Note(FinalisD + 3), // F (degree 2)
            Note(FinalisD + 2)  // E (degree 1) — landing
        };

        var participatory = ImmutableArray.Create(
            new CadencePattern
            {
                Id = "participatory_step_down",
                Name = "Participatory Step Down",
                DegreeSequence = new List<int> { 1, 0 },
                PreferredApproachDirection = 1,
                Weight = 1.0f,
                Target = CadenceTarget.Participatory
            });

        var table = new CadenceDetectionTable(
            ImmutableArray<CadencePattern>.Empty,
            ImmutableArray<CadencePattern>.Empty,
            participatory);

        var contract = ModalContract.Get(1);
        var result = CadenceDetector.Detect(entries, endIndex: 2, contract, FinalisD, table);

        Assert.True(result.Detected, "Participatory pattern anchored to landing pitch should match F→E arrival.");
        Assert.Equal(CadenceTarget.Participatory, result.Target);
        Assert.Equal("participatory_step_down", result.PatternId);
    }

    [Fact]
    public void Detect_FinalAndTenorOutrankParticipatory_WhenBothMatch()
    {
        // Land on D (the final). A direct 1-0 final cadence (E→D) should be picked
        // over any participatory match because Final/Tenor are checked first and a
        // higher-weight final pattern wins.
        var entries = new List<TimedPitchEntry>
        {
            Note(FinalisD + 2), // E
            Note(FinalisD)      // D — finalis
        };

        var participatory = ImmutableArray.Create(
            new CadencePattern
            {
                Id = "participatory_step_down",
                Name = "Participatory Step Down",
                DegreeSequence = new List<int> { 1, 0 },
                PreferredApproachDirection = 1,
                Weight = 0.5f, // weaker than default final patterns
                Target = CadenceTarget.Participatory
            });

        var defaults = CadenceDetectionTable.CreateDefault();
        var table = new CadenceDetectionTable(
            defaults.FinalCadences,
            defaults.TenorCadences,
            participatory);

        var contract = ModalContract.Get(1);
        var result = CadenceDetector.Detect(entries, endIndex: 1, contract, FinalisD, table);

        Assert.True(result.Detected);
        Assert.Equal(CadenceTarget.Final, result.Target);
    }
}
