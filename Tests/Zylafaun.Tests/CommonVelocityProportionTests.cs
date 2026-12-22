using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D520 tenth amendment (his word 2026-12-22): the velocity lane's wheel over several open
    /// level sliders multiplies every note by one common factor (D290) and stops all the open
    /// voices together as soon as any one note reaches 0 or 127. Before, a note reaching 127
    /// stopped there on its own while the others went on rising. Pure arithmetic.
    /// </summary>
    public class CommonVelocityProportionTests
    {
        private const int Notch = CommonVelocityProportion.WheelStepsPerNotch;

        /// <summary>The captured velocities of the open voices, the wheel's travel and its factor.</summary>
        private sealed class Wheel
        {
            public readonly int[] Captured;
            public readonly (double Lowest, double Highest) Range;
            public int Travel;
            public double Factor = 1.0;

            public Wheel(params int[] captured)
            {
                Captured = captured;
                Range = CommonVelocityProportion.FactorRange(captured);
            }

            public int[] Velocities => Captured.Select(v => CommonVelocityProportion.Scaled(v, Factor)).ToArray();

            /// <summary>Turns the wheel one notch at a time; returns the velocities after each notch.</summary>
            public List<int[]> Turn(int notches)
            {
                var after = new List<int[]>();
                int step = notches > 0 ? Notch : -Notch;
                for (int i = 0; i < System.Math.Abs(notches); i++)
                {
                    (Travel, Factor) = CommonVelocityProportion.Turn(Travel, step, Range);
                    after.Add(Velocities);
                }
                return after;
            }
        }

        [Fact]
        public void TurningUp_StopsEveryNote_WhenTheLoudestReaches127()
        {
            // Two voices: 40 and 80 in one, 100 in the other.
            var wheel = new Wheel(40, 80, 100);
            var steps = wheel.Turn(40);

            Assert.All(steps, v => Assert.True(v.Max() <= 127));
            Assert.Equal(new[] { 51, 102, 127 }, wheel.Velocities);
            // Under the old arithmetic 40 notches gave the factor 1.8: 72, 144 held at 127, 180 held at 127.
            Assert.Equal(1, wheel.Velocities.Count(v => v == 127));

            // Further turning changes nothing.
            wheel.Turn(5);
            Assert.Equal(new[] { 51, 102, 127 }, wheel.Velocities);
        }

        [Fact]
        public void TurningDown_StopsEveryNote_WhenTheSoftestReaches0()
        {
            var wheel = new Wheel(40, 80, 100);
            var steps = wheel.Turn(-80);

            Assert.Equal(0, wheel.Velocities[0]);
            Assert.True(wheel.Velocities[1] > 0 && wheel.Velocities[2] > 0);
            int[] atTheStop = wheel.Velocities;
            wheel.Turn(-5);
            Assert.Equal(atTheStop, wheel.Velocities);
            // A note that was louder never becomes softer than another on the way.
            Assert.All(steps, v => Assert.True(v[0] <= v[1] && v[1] <= v[2]));
        }

        [Fact]
        public void TurningBackToWhereTheWheelBegan_GivesTheCapturedVelocitiesExactly()
        {
            var wheel = new Wheel(37, 81, 103);
            wheel.Turn(40);
            Assert.Equal(127, wheel.Velocities.Max());

            // Back, one notch at a time, until the travel is where it began.
            int back = 0;
            while (wheel.Travel > 0) { wheel.Turn(-1); back++; }
            Assert.Equal(0, wheel.Travel);
            Assert.Equal(new[] { 37, 81, 103 }, wheel.Velocities);
            // Only the notches that moved the notes are counted back (the travel passed the stop by one notch).
            Assert.True(back < 40, $"{back} notches back");

            // The same from the bottom.
            wheel.Turn(-200);
            Assert.Equal(0, wheel.Velocities.Min());
            while (wheel.Travel < 0) wheel.Turn(1);
            Assert.Equal(new[] { 37, 81, 103 }, wheel.Velocities);
        }

        [Fact]
        public void ANoteAlreadyAt127_HoldsTheWheelFromRising_AndANoteAt0_FromFalling()
        {
            var high = new Wheel(127, 60);
            high.Turn(3);
            Assert.Equal(new[] { 127, 60 }, high.Velocities);
            high.Turn(-3);
            Assert.Equal(new[] { 119, 56 }, high.Velocities);

            var low = new Wheel(0, 60);
            low.Turn(-3);
            Assert.Equal(new[] { 0, 60 }, low.Velocities);
            low.Turn(3);
            Assert.Equal(new[] { 0, 64 }, low.Velocities);
        }

        [Fact]
        public void AVoiceOfSoftNotes_StopsAtTheOldCeiling()
        {
            // The loudest is 20: 127 would need a factor above 6, so the ceiling of 4 holds first.
            var wheel = new Wheel(10, 20);
            wheel.Turn(400);
            Assert.Equal(new[] { 40, 80 }, wheel.Velocities);
        }
    }
}
