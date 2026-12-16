using System.Linq;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Curves;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D520 (his order 2026-11-16): a function lane's range scale. D520 fourth amendment
    /// (2026-11-17): it works about the AVERAGE of the control points' set values and keeps
    /// their order — at −1 every value is shown at the average; at 0 at its set value; at +1
    /// the points are spread about the average until the first reaches the top or the bottom.
    /// The control points' set values never change. Pure model work but the border colour.
    /// </summary>
    public class CurveRangeScaleTests
    {
        private static StartPositionEx At(int measure, int beat = 1) => StartPositionEx.Create(measure, beat);

        /// <summary>Straight spans; set values 0.4, 0.8, 0.6 at measures 1, 3, 5.</summary>
        private static PiecewiseCurve NewCurve() => new PiecewiseCurve(
            new MeasureSpanEx(At(1), At(5)),
            new[] { new MeteredAnchor(At(1), 0.4), new MeteredAnchor(At(3), 0.8), new MeteredAnchor(At(5), 0.6) },
            new[] { new SegmentDef(CurveSegmentKind.Linear, new LinearParams()), new SegmentDef(CurveSegmentKind.Linear, new LinearParams()) });

        [Fact]
        public void AtZero_EveryValueIsItsSetValue()
        {
            var curve = NewCurve();
            Assert.Equal(0.0, curve.RangeScale);
            Assert.Equal(0.4, curve.Evaluate(At(1)), 9);
            Assert.Equal(0.6, curve.Evaluate(At(2)), 9);
            Assert.Equal(0.8, curve.Evaluate(At(3)), 9);
        }

        [Fact]
        public void AtMinusOne_EveryValueIsOnTheAverage()
        {
            var curve = NewCurve();                // average of 0.4, 0.8, 0.6 is 0.6
            curve.RangeScale = -1.0;
            Assert.Equal(0.6, curve.Evaluate(At(1)), 9);
            Assert.Equal(0.6, curve.Evaluate(At(3)), 9);
            Assert.Equal(0.6, curve.Evaluate(At(4)), 9);
            Assert.Equal(0.8, curve.Anchors[1].Y); // the set value is untouched
        }

        [Fact]
        public void BetweenMinusOneAndZero_EachValueStandsThatFractionOfItsDistanceFromTheAverage()
        {
            var curve = NewCurve();
            curve.RangeScale = -0.5;
            Assert.Equal(0.5, curve.Evaluate(At(1)), 9);  // 0.4 is 0.2 below 0.6: now 0.1 below
            Assert.Equal(0.7, curve.Evaluate(At(3)), 9);  // 0.8 is 0.2 above: now 0.1 above
            Assert.Equal(0.6, curve.Evaluate(At(5)), 9);  // on the average: stays
            Assert.Equal(0.7, curve.ShownValue(0.8), 9);
        }

        [Fact]
        public void AtPlusOne_ThePointsSpreadAboutTheAverageUntilTheFirstReachesAnEdge()
        {
            // Average 0.6: the highest (0.8, 0.2 above) reaches the top at twice its distance,
            // before the lowest (0.4, 0.2 below; 0.6 of room) reaches the bottom.
            var curve = NewCurve();
            curve.RangeScale = 1.0;
            Assert.Equal(0.2, curve.Evaluate(At(1)), 9);
            Assert.Equal(1.0, curve.Evaluate(At(3)), 9);
            Assert.Equal(0.6, curve.Evaluate(At(5)), 9);
        }

        [Fact]
        public void BetweenZeroAndPlusOne_ThePointsArePartWayToTheirSpread()
        {
            var curve = NewCurve();
            curve.RangeScale = 0.5;               // factor 1.5 (halfway from 1 to 2)
            Assert.Equal(0.3, curve.Evaluate(At(1)), 9);
            Assert.Equal(0.9, curve.Evaluate(At(3)), 9);
            Assert.Equal(0.6, curve.Evaluate(At(5)), 9);
        }

        [Fact]
        public void ThePointsOrderNeverChanges()
        {
            var ys = new[] { 0.05, 0.9, 0.5, 0.3, 0.95, 0.62, 0.1 };
            var anchors = ys.Select((y, i) => new MeteredAnchor(At(i + 1), y)).ToArray();
            foreach (double scale in new[] { -0.9, -0.5, -0.1, 0.1, 0.5, 0.9, 1.0 })
            {
                var curve = new PiecewiseCurve(new MeasureSpanEx(At(1), At(ys.Length)), anchors);
                curve.RangeScale = scale;
                var shown = ys.Select(curve.ShownValue).ToArray();
                for (int i = 0; i < ys.Length; i++)
                    for (int j = 0; j < ys.Length; j++)
                        if (ys[i] < ys[j]) Assert.True(shown[i] < shown[j], $"scale {scale}: {ys[i]} shown at or above {ys[j]}");
                Assert.All(shown, v => Assert.InRange(v, 0.0, 1.0));
                // The average itself does not move.
                Assert.Equal(ys.Average(), curve.ShownValue(ys.Average()), 9);
            }
        }

        [Fact]
        public void OneSetValueThroughout_HasNothingToScale()
        {
            var curve = new PiecewiseCurve(new MeasureSpanEx(At(1), At(5)),
                new[] { new MeteredAnchor(At(1), 0.5), new MeteredAnchor(At(5), 0.5) });
            curve.RangeScale = 1.0;
            Assert.Equal(0.5, curve.Evaluate(At(3)), 9);
            curve.RangeScale = -0.5;
            Assert.Equal(0.5, curve.Evaluate(At(3)), 9);
        }

        [Fact]
        public void SetValueHeight_IgnoresTheRangeScale_AndAMovedPointIsFollowed()
        {
            var curve = NewCurve();
            curve.RangeScale = 1.0;
            Assert.Equal(0.6, curve.EvaluateSetValue(At(2)), 9);
            // The lowest point is raised to 0.6: set values 0.6, 0.8, 0.6, average 2/3; the
            // highest (2/15 above) reaches the top at two and a half times its distance.
            curve.SetAnchor(0, curve.Anchors[0] with { Y = 0.6 });
            Assert.Equal(0.5, curve.Evaluate(At(1)), 9);
            Assert.Equal(1.0, curve.Evaluate(At(3)), 9);
            Assert.Equal(0.5, curve.Evaluate(At(5)), 9);
        }

        [Fact]
        public void RangeScale_IsKeptWithinMinusOneAndPlusOne_AndAnnouncesAChange()
        {
            var curve = NewCurve();
            int changes = 0;
            curve.Changed += (_, _) => changes++;
            curve.RangeScale = 3.0;
            Assert.Equal(1.0, curve.RangeScale);
            curve.RangeScale = -3.0;
            Assert.Equal(-1.0, curve.RangeScale);
            curve.RangeScale = -1.0; // no change
            Assert.Equal(2, changes);
        }

        [Fact]
        public void RangeScale_IsSavedWithTheCurve_AndLeftOutOfTheFileAtZero()
        {
            var curve = NewCurve();
            Assert.Null(CurveSerializer.ToDto(curve).RangeScale);
            curve.RangeScale = -0.25;
            var dto = CurveSerializer.ToDto(curve);
            Assert.Equal(-0.25, dto.RangeScale);
            var read = CurveSerializer.FromDto(dto);
            Assert.Equal(-0.25, read.RangeScale);
            Assert.Equal(0.8, read.Anchors[1].Y);
            Assert.Equal(0.75, read.Evaluate(At(3)), 9); // 0.2 above the average 0.6, at three quarters
        }

        [Fact]
        public void RangeScale_IsUndoneAndRedoneWithTheCurve()
        {
            var curve = NewCurve();
            var before = CurveSnapshot.Capture(curve);
            curve.RangeScale = 0.75;
            var after = CurveSnapshot.Capture(curve);
            Assert.NotEqual(before.Reading, after.Reading);
            before.RestoreInto(curve);
            Assert.Equal(0.0, curve.RangeScale);
            after.RestoreInto(curve);
            Assert.Equal(0.75, curve.RangeScale);
        }

        [Fact]
        public void BorderColour_IsHisThreeColoursAtMinusOneZeroAndPlusOne()
        {
            // Hue, saturation 98, brightness 75: 0 at −1, 116 at 0, 273 at +1.
            Assert.Equal(FunctionChannelLane.ColorFromHsb(0, 0.98, 0.75), FunctionChannelLane.RangeScaleBorderColor(-1));
            Assert.Equal(FunctionChannelLane.ColorFromHsb(116, 0.98, 0.75), FunctionChannelLane.RangeScaleBorderColor(0));
            Assert.Equal(FunctionChannelLane.ColorFromHsb(273, 0.98, 0.75), FunctionChannelLane.RangeScaleBorderColor(1));
            Assert.Equal(Color.FromRgb(191, 4, 4), FunctionChannelLane.RangeScaleBorderColor(-1));
            Assert.Equal(Color.FromRgb(16, 191, 4), FunctionChannelLane.RangeScaleBorderColor(0));
            Assert.Equal(Color.FromRgb(107, 4, 191), FunctionChannelLane.RangeScaleBorderColor(1));
        }
    }
}
