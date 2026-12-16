using Xunit;
using Zylafaun.Models.Theory;

namespace Zylafaun.Tests;

/// <summary>
/// Velocity against loudness, on the SoundFont 2 / DLS default curve that General
/// MIDI devices follow: attenuation = 40 · log10(127 / velocity).
/// </summary>
public class MidiVelocityTests
{
    [Fact]
    public void NoAttenuation_IsTheLoudestVelocity()
    {
        Assert.Equal(127, MidiVelocity.FromAttenuationDb(0));
        Assert.Equal(127, MidiVelocity.FromAttenuationDb(-3)); // nothing louder than full
    }

    [Theory]
    [InlineData(5, 95)]    // one accent level down at 5 dB
    [InlineData(10, 71)]
    [InlineData(15, 54)]
    [InlineData(20, 40)]
    public void EachStepDown_TakesTheStandardCurve(double db, int expected)
    {
        Assert.Equal(expected, MidiVelocity.FromAttenuationDb(db));
    }

    [Fact]
    public void SixDecibels_IsAboutHalfTheAmplitude()
    {
        // 6 dB is the textbook halving; on this curve that is a velocity ratio of
        // 10^(-6/40) = 0.708, not 0.5 — which is exactly why accents stated in
        // decibels must not be subtracted from the velocity number directly.
        int half = MidiVelocity.FromAttenuationDb(6);
        Assert.InRange(half, 89, 91);
    }

    [Fact]
    public void DeepAttenuation_StillSounds()
    {
        // A note must never fall to velocity 0, which is a note-off, not a quiet note.
        Assert.Equal(1, MidiVelocity.FromAttenuationDb(500));
        Assert.True(MidiVelocity.FromAttenuationDb(40) >= 1);
    }

    [Theory]
    [InlineData(127)]
    [InlineData(96)]
    [InlineData(64)]
    [InlineData(32)]
    public void AttenuationAndVelocity_AreInverses(int velocity)
    {
        double db = MidiVelocity.AttenuationDbOf(velocity);
        Assert.Equal(velocity, MidiVelocity.FromAttenuationDb(db));
    }

    [Fact]
    public void FullVelocity_IsTheZeroDecibelReference()
    {
        Assert.Equal(0, MidiVelocity.AttenuationDbOf(127), 6);
    }
}
