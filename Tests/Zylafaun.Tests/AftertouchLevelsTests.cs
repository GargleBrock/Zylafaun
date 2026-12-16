using System;
using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The arithmetic behind ruling D136's first amendment: reading a note's
    /// aftertouch curve, and turning a level into the polyphonic key pressure byte
    /// that sounds it.
    ///
    /// <para>The decibel figures asserted here are MEASURED, not derived on paper:
    /// they come from rendering one note through the 8' Diapason offscreen and
    /// taking the RMS. They are pinned so a later change to the modulator or the
    /// encoding cannot quietly move what a drawn curve sounds like.</para>
    /// </summary>
    public class AftertouchLevelsTests
    {
        // ---- the pressure encoding ----

        [Fact]
        public void AtTheCeiling_SendsNoAttenuation()
        {
            // A note struck at the ceiling and standing at the ceiling needs no
            // pressure at all — which is also why an untouched note is unaffected.
            Assert.Equal(0, AftertouchLevels.PressureByte(100, 100));
            Assert.Equal(0, AftertouchLevels.PressureByte(64, 64));
        }

        [Fact]
        public void AboveTheCeiling_ClampsToTheCeiling()
        {
            // The ceiling is the loudest a curve can reach, by design: attenuation
            // cannot go below zero, so there is nothing above it to reach for.
            Assert.Equal(0, AftertouchLevels.PressureByte(127, 100));
            Assert.Equal(0, AftertouchLevels.PressureByte(110, 100));
        }

        [Fact]
        public void BelowTheCeiling_AttenuatesAndRisesMonotonically()
        {
            int p80 = AftertouchLevels.PressureByte(80, 100);
            int p64 = AftertouchLevels.PressureByte(64, 100);
            int p20 = AftertouchLevels.PressureByte(20, 100);

            Assert.True(p80 > 0);
            Assert.True(p64 > p80);
            Assert.True(p20 > p64);
        }

        [Theory]
        // ceiling, level, decibels below the level-127 level that the note should sound at
        [InlineData(100, 80, -8.0)]
        [InlineData(100, 64, -11.9)]
        [InlineData(100, 20, -32.1)]
        [InlineData(64, 40, -20.0)]
        [InlineData(64, 20, -32.1)]
        public void ThePressureByte_LandsTheLevelWhereItWasMeasuredToLand(int ceiling, int level, double expectedDb)
        {
            // What the synthesizer ends up applying: the note's own velocity
            // attenuation (it was struck at the ceiling) plus what the modulator adds
            // for this pressure byte.
            int pressure = AftertouchLevels.PressureByte(level, ceiling);
            double totalCb = AftertouchLevels.AttenuationCentibels(ceiling)
                             + AftertouchLevels.FullScaleCentibels * pressure / 127.0;

            // Half a decibel of slack: the byte is quantized at 0.76 dB per step, and
            // the measured figures are quoted to a tenth.
            Assert.InRange(-totalCb / 10.0, expectedDb - 0.5, expectedDb + 0.5);
        }

        [Theory]
        [InlineData(110, 2.4)]
        [InlineData(100, 4.1)]
        [InlineData(80, 8.0)]
        [InlineData(64, 11.9)]
        public void HeadroomMatchesTheMeasuredExchangeRate(int ceiling, double expectedDb)
        {
            Assert.InRange(AftertouchLevels.HeadroomDb(ceiling), expectedDb - 0.1, expectedDb + 0.1);
        }

        // ---- reading the curve ----

        private static readonly List<AftertouchSegmentKind> Linear2 =
            new() { AftertouchSegmentKind.Linear, AftertouchSegmentKind.Linear };

        [Fact]
        public void NoAnchors_HoldsTheNotesOwnVelocity()
        {
            Assert.Equal(90, AftertouchLevels.LevelAt(null, null, 90, 480, 0));
            Assert.Equal(90, AftertouchLevels.LevelAt(new List<NoteAftertouchAnchor>(), null, 90, 480, 240));
        }

        [Fact]
        public void TheCurveStartsAtTheNotesVelocityAndPassesThroughItsAnchor()
        {
            var anchors = new List<NoteAftertouchAnchor> { new(240, 40) };

            Assert.Equal(100, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 0));
            Assert.Equal(40, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 240));
        }

        [Fact]
        public void AfterTheLastAnchor_TheLevelIsHeldToTheNoteEnd()
        {
            var anchors = new List<NoteAftertouchAnchor> { new(240, 40) };

            Assert.Equal(40, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 360));
            Assert.Equal(40, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 480));
        }

        [Fact]
        public void ALinearSegmentInterpolatesEvenly()
        {
            var anchors = new List<NoteAftertouchAnchor> { new(240, 40) };

            // Halfway from the onset level 100 to the anchor level 40.
            Assert.Equal(70, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 120));
        }

        [Fact]
        public void PastTheNoteEnd_ReadsAsTheNoteEnd()
        {
            // The curve runs the length of its own note and no further (D136): there
            // is nothing to modulate once the note has stopped.
            var anchors = new List<NoteAftertouchAnchor> { new(240, 40) };
            Assert.Equal(40, AftertouchLevels.LevelAt(anchors, Linear2, 100, 480, 5000));
        }

        [Fact]
        public void ACurveSegmentStillMeetsItsEndpointsExactly()
        {
            // The spline may bend between the points but must not miss them, or what
            // is heard would part company with what the lane draws.
            var anchors = new List<NoteAftertouchAnchor> { new(160, 30), new(320, 110) };
            var kinds = new List<AftertouchSegmentKind>
            {
                AftertouchSegmentKind.Curve,
                AftertouchSegmentKind.Curve,
                AftertouchSegmentKind.Curve
            };

            Assert.Equal(100, AftertouchLevels.LevelAt(anchors, kinds, 100, 480, 0));
            Assert.Equal(30, AftertouchLevels.LevelAt(anchors, kinds, 100, 480, 160));
            Assert.Equal(110, AftertouchLevels.LevelAt(anchors, kinds, 100, 480, 320));
        }

        [Fact]
        public void ACurveSegmentNeverOvershootsItsOwnEndpoints()
        {
            // The lane's spline is slope-limited precisely so a curve cannot swing
            // outside the values it joins; an overshoot here would be audible as a
            // level the user never drew.
            var anchors = new List<NoteAftertouchAnchor> { new(160, 30), new(320, 110) };
            var kinds = new List<AftertouchSegmentKind>
            {
                AftertouchSegmentKind.Curve,
                AftertouchSegmentKind.Curve,
                AftertouchSegmentKind.Curve
            };

            for (ulong t = 0; t <= 160; t += 8)
            {
                int v = AftertouchLevels.LevelAt(anchors, kinds, 100, 480, t);
                Assert.InRange(v, 30, 100);
            }
            for (ulong t = 160; t <= 320; t += 8)
            {
                int v = AftertouchLevels.LevelAt(anchors, kinds, 100, 480, t);
                Assert.InRange(v, 30, 110);
            }
        }

        [Fact]
        public void CeilingsOutsideTheMidiRangeAreBroughtBackIntoIt()
        {
            Assert.Equal(127, AftertouchLevels.ClampCeiling(500));
            Assert.Equal(1, AftertouchLevels.ClampCeiling(0));
            Assert.Equal(1, AftertouchLevels.ClampCeiling(-30));
        }
    }
}
