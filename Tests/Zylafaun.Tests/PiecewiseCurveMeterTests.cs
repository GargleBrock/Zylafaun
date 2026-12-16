using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-001, closed 2026-10-18 on his report that a tempo line between two control
    /// points on either side of a bar line "has a sharp angle at the measure bar ... as
    /// if there were another control very near, or at the measure bar": a function curve
    /// held by a composition measures the distance between its control points by that
    /// composition's meters, not by four beats to every measure.
    /// </summary>
    public class PiecewiseCurveMeterTests
    {
        private static StartPositionEx At(int measure, int beat) => StartPositionEx.Create(measure, beat);

        private static Composition NewComposition(int beats, int unit, int measures = 4)
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: measures);
            string meterId = comp.RegisterMeter(new ZyMeter(new TimeSignature(beats, unit)));
            for (int m = 1; m <= measures; m++) comp.AssignMeterToMeasure(m, meterId);
            return comp;
        }

        /// <summary>
        /// A straight line from measure 1 beat 1 (level 0) to measure 2 beat 2 (level 1),
        /// read at measure 2 beat 1. In 3/4 the line is four quarters long and the reading
        /// point three quarters in, so the level is 0.75. Counted four beats to the measure
        /// the line would be five long and the point four in: 0.8.
        /// </summary>
        private static PiecewiseCurve NewLine() => new PiecewiseCurve(
            new MeasureSpanEx(At(1, 1), At(5, 1)),
            new[] { new MeteredAnchor(At(1, 1), 0.0), new MeteredAnchor(At(2, 2), 1.0) },
            new[] { new SegmentDef(CurveSegmentKind.Linear, new LinearParams()) });

        [Fact]
        public void InThreeFour_TheLineProgressesByTheRealBarLength()
        {
            var comp = NewComposition(3, 4);
            var curve = NewLine();
            comp.SetFunctionCurve(0, "test", curve);

            Assert.Equal(0.75, curve.Evaluate(At(2, 1)), 6);
        }

        [Fact]
        public void InFourFour_TheReadingIsUnchanged()
        {
            var comp = NewComposition(4, 4);
            var curve = NewLine();
            comp.SetFunctionCurve(0, "test", curve);

            Assert.Equal(0.8, curve.Evaluate(At(2, 1)), 6);
        }

        [Fact]
        public void OutsideAnyComposition_FourBeatsToTheMeasureStillStand()
        {
            Assert.Equal(0.8, NewLine().Evaluate(At(2, 1)), 6);
        }

        [Fact]
        public void ACurveReadBackFromTheCompositionCarriesTheRuler()
        {
            var comp = NewComposition(3, 4);
            var curve = NewLine();
            comp.SetFunctionCurve(0, "test", curve);
            curve.TimeRuler = null;   // as a curve loaded from a file arrives

            Assert.True(comp.TryGetFunctionCurve(0, "test", out var read));
            Assert.NotNull(((PiecewiseCurve)read!).TimeRuler);
            Assert.Equal(0.75, read.Evaluate(At(2, 1)), 6);
        }

        [Fact]
        public void APositionPastTheLastMeasureContinuesAtItsMeter()
        {
            var comp = NewComposition(3, 4, measures: 2);

            Assert.Equal(3.0, comp.QuarterNoteTimeOf(At(2, 1)), 6);
            Assert.Equal(6.0, comp.QuarterNoteTimeOf(At(3, 1)), 6);
            Assert.Equal(7.0, comp.QuarterNoteTimeOf(At(3, 2)), 6);
        }
    }
}
