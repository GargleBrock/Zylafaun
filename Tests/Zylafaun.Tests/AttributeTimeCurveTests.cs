using System.Linq;
using Xunit;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// D450: an attribute may carry a drawn time shape — a curve in proportions of its span —
/// or none at all, its shape then drawn when it is applied. The curve is copied, not
/// shared; it is part of the attribute's identity; and it survives the saved form.
/// </summary>
public class AttributeTimeCurveTests
{
    private static TimeCurve Rise() => new()
    {
        Points =
        {
            new TimeCurvePoint { X = 0, Y = 0.2, CurvedToNext = true },
            new TimeCurvePoint { X = 0.4, Y = 0.9 },
            new TimeCurvePoint { X = 1, Y = 0.5 },
        },
    };

    private static ZyAttribute Attribute(TimeCurve? curve, BasicCurveShape? shape = null) => new()
    {
        Name = "Swell",
        TimeShape = shape,
        TimeCurve = curve,
        Atoms = { new Atom { Symbol = Zylafaun.Models.ZySymbol.Tempo } },
    };

    [Fact]
    public void NoShapeAndNoCurve_IsDefinedWhenApplied()
    {
        Assert.True(Attribute(null).ShapeDefinedWhenApplied);
        Assert.False(Attribute(Rise()).ShapeDefinedWhenApplied);
        Assert.False(Attribute(null, BasicCurveShape.Constant).ShapeDefinedWhenApplied);
    }

    [Fact]
    public void Curve_IsValidatedByItsPlacesAndHeights()
    {
        Assert.True(Rise().IsValid);
        Assert.True(TimeCurve.Level(0.3).IsValid);
        var outOfOrder = Rise();
        outOfOrder.Points[1].X = 0;
        Assert.False(outOfOrder.IsValid);
        var tooHigh = Rise();
        tooHigh.Points[2].Y = 1.5;
        Assert.False(tooHigh.IsValid);
    }

    [Fact]
    public void LinearValueAt_ReadsBetweenAnchors()
    {
        var curve = Rise();
        Assert.Equal(0.2, curve.LinearValueAt(0), 9);
        Assert.Equal(0.9, curve.LinearValueAt(0.4), 9);
        Assert.Equal(0.7, curve.LinearValueAt(0.7), 9);
        Assert.Equal(0.5, curve.LinearValueAt(1.2), 9);
    }

    [Fact]
    public void Clone_AndCopyFrom_CopyTheCurve_NotShareIt()
    {
        var original = Attribute(Rise());
        var clone = original.Clone();
        clone.TimeCurve!.Points[1].Y = 0.1;
        Assert.Equal(0.9, original.TimeCurve!.Points[1].Y);

        var target = Attribute(null);
        target.CopyFrom(original);
        target.TimeCurve!.Points[0].Y = 0.0;
        Assert.Equal(0.2, original.TimeCurve.Points[0].Y);
    }

    [Fact]
    public void Curve_IsPartOfTheAttributesIdentity()
    {
        string none = Attribute(null).ComputeContentHash();
        string drawn = Attribute(Rise()).ComputeContentHash();
        var bent = Rise();
        bent.Points[1].CurvedToNext = true;
        Assert.NotEqual(none, drawn);
        Assert.NotEqual(drawn, Attribute(bent).ComputeContentHash());
        Assert.Equal(drawn, Attribute(Rise()).ComputeContentHash());
    }

    [Fact]
    public void Curve_SurvivesTheSavedForm()
    {
        var back = CompositionMapper.FromDto(CompositionMapper.ToDto(Attribute(Rise())));
        Assert.NotNull(back.TimeCurve);
        Assert.Equal(Rise().Points.Select(p => (p.X, p.Y, p.CurvedToNext)),
                     back.TimeCurve!.Points.Select(p => (p.X, p.Y, p.CurvedToNext)));
        // A drawn curve reads as a Curve time shape (D456).
        Assert.Equal(BasicCurveShape.Curve, back.TimeShape);

        var none = CompositionMapper.FromDto(CompositionMapper.ToDto(Attribute(null)));
        Assert.True(none.ShapeDefinedWhenApplied);
    }

    [Fact]
    public void Curve_RoundTripsThroughTheFunctionLanesCurve()
    {
        var lane = TimeCurveLaneMapping.ToLaneCurve(Rise());
        Assert.Equal(3, lane.Anchors.Count);
        Assert.Equal(Zylafaun.Models.Curves.CurveSegmentKind.CubicBezier, lane.Segments[0].Kind);
        Assert.Equal(Zylafaun.Models.Curves.CurveSegmentKind.Linear, lane.Segments[1].Kind);

        var back = TimeCurveLaneMapping.FromLaneCurve(lane);
        Assert.True(back.IsValid);
        Assert.Equal(3, back.Points.Count);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(Rise().Points[i].X, back.Points[i].X, 3);
            Assert.Equal(Rise().Points[i].Y, back.Points[i].Y, 9);
            Assert.Equal(Rise().Points[i].CurvedToNext, back.Points[i].CurvedToNext);
        }
    }

    [Fact]
    public void LanePlaces_MapAcrossTheWholeSpan()
    {
        Assert.Equal(0, TimeCurveLaneMapping.PlaceOf(TimeCurveLaneMapping.PositionAt(0)), 9);
        Assert.Equal(1, TimeCurveLaneMapping.PlaceOf(TimeCurveLaneMapping.PositionAt(1)), 9);
        Assert.Equal(0.375, TimeCurveLaneMapping.PlaceOf(TimeCurveLaneMapping.PositionAt(0.375)), 4);
        Assert.Equal(TimeCurveLaneMapping.Measures + 1, TimeCurveLaneMapping.PositionAt(1).MeasureNumber);
    }

    [Fact]
    public void AMembersAssetCurve_SurvivesTheCompositionFile()
    {
        var comp = new Zylafaun.Models.Composition { Title = "Curve file" };
        var section = new FormSection { Label = "A", RelativeWeight = 1.0 };
        section.TimelineAttributes.Add(Attribute(Rise()));
        section.TimelineAttributes.Add(Attribute(null));
        comp.SketchForm.Members.Add(section);

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ZylafaunCurveFile_" + System.Guid.NewGuid().ToString("N") + ".zycomp");
        try
        {
            CompositionFileService.Save(comp, path);
            var loaded = CompositionFileService.Load(path).Composition;
            var back = (FormSection)loaded.SketchForm.Members[0];
            var curve = back.TimelineAttributes[0].TimeCurve;
            Assert.NotNull(curve);
            Assert.Equal(Rise().Points.Select(p => (p.X, p.Y, p.CurvedToNext)),
                         curve!.Points.Select(p => (p.X, p.Y, p.CurvedToNext)));
            Assert.True(back.TimelineAttributes[1].ShapeDefinedWhenApplied);
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public void UnreadableCurve_IsDroppedOnLoad()
    {
        var dto = CompositionMapper.ToDto(Attribute(Rise()));
        dto.TimeCurve![1].X = 2;
        Assert.Null(CompositionMapper.FromDto(dto).TimeCurve);
    }

    /// <summary>A tent: up to the middle, down to the end, both stretches straight.</summary>
    private static TimeCurve Tent() => new()
    {
        Points =
        {
            new TimeCurvePoint { X = 0, Y = 0.2 },
            new TimeCurvePoint { X = 0.5, Y = 1.0 },
            new TimeCurvePoint { X = 1, Y = 0.0 },
        },
    };

    // D451: the stretch of a curve over part of its span, and the curve with that stretch
    // replaced.

    [Fact]
    public void StretchOf_CutsTheCurveAtTheStretchsEnds_AndRespansIt()
    {
        var stretch = TimeCurveLaneMapping.StretchOf(Tent(), 0.25, 0.75);
        Assert.True(stretch.IsValid);
        Assert.Equal(3, stretch.Points.Count);
        Assert.Equal(0.6, stretch.Points[0].Y, 3);   // the tent's height a quarter of the way up
        Assert.Equal(0.5, stretch.Points[1].X, 9);   // the peak, now at the stretch's middle
        Assert.Equal(1.0, stretch.Points[1].Y, 9);
        Assert.Equal(0.5, stretch.Points[2].Y, 3);   // the tent's height a quarter of the way down
    }

    [Fact]
    public void StretchOf_TheWholeSpan_IsTheCurveItself()
    {
        var stretch = TimeCurveLaneMapping.StretchOf(Tent(), 0, 1);
        Assert.Equal(Tent().Points.Select(p => (p.X, p.Y)), stretch.Points.Select(p => (p.X, p.Y)));
    }

    [Fact]
    public void StretchOf_KeepsTheKindEnteringTheStretch()
    {
        var whole = Tent();
        whole.Points[0].CurvedToNext = true;
        var stretch = TimeCurveLaneMapping.StretchOf(whole, 0.25, 0.75);
        Assert.True(stretch.Points[0].CurvedToNext);    // the first stretch was curved
        Assert.False(stretch.Points[1].CurvedToNext);   // the second was straight
    }

    [Fact]
    public void Spliced_ReplacesTheStretch_AndKeepsTheRest()
    {
        var drawn = new TimeCurve
        {
            Points =
            {
                new TimeCurvePoint { X = 0, Y = 0.6 },
                new TimeCurvePoint { X = 0.5, Y = 0.1 },
                new TimeCurvePoint { X = 1, Y = 0.5 },
            },
        };
        var spliced = TimeCurveLaneMapping.Spliced(Tent(), 0.25, 0.75, drawn);
        Assert.True(spliced.IsValid);
        Assert.Equal(new[] { 0.0, 0.25, 0.5, 0.75, 1.0 }, spliced.Points.Select(p => p.X));
        Assert.Equal(new[] { 0.2, 0.6, 0.1, 0.5, 0.0 }, spliced.Points.Select(p => p.Y));
    }

    [Fact]
    public void Spliced_KeepsTheKindRunningOutOfTheStretch()
    {
        var whole = Tent();
        whole.Points[1].CurvedToNext = true;   // the stretch from the peak down is curved
        var drawn = TimeCurve.Level(0.3);
        var spliced = TimeCurveLaneMapping.Spliced(whole, 0.25, 0.75, drawn);
        Assert.Equal(new[] { 0.0, 0.25, 0.75, 1.0 }, spliced.Points.Select(p => p.X));
        Assert.False(spliced.Points[0].CurvedToNext);   // into the stretch: the tent's first, straight
        Assert.False(spliced.Points[1].CurvedToNext);   // the drawn line
        Assert.True(spliced.Points[2].CurvedToNext);    // out of the stretch: the tent's second, curved
    }

    [Fact]
    public void Spliced_OverTheWholeSpan_IsTheDrawnCurve()
    {
        var drawn = TimeCurve.Level(0.3);
        var spliced = TimeCurveLaneMapping.Spliced(Tent(), 0, 1, drawn);
        Assert.Equal(drawn.Points.Select(p => (p.X, p.Y)), spliced.Points.Select(p => (p.X, p.Y)));
    }

    [Fact]
    public void Spliced_ThenStretched_GivesTheDrawnCurveBack()
    {
        var drawn = new TimeCurve
        {
            Points =
            {
                new TimeCurvePoint { X = 0, Y = 0.6 },
                new TimeCurvePoint { X = 0.4, Y = 0.1 },
                new TimeCurvePoint { X = 1, Y = 0.5 },
            },
        };
        var spliced = TimeCurveLaneMapping.Spliced(Tent(), 0.25, 0.75, drawn);
        var back = TimeCurveLaneMapping.StretchOf(spliced, 0.25, 0.75);
        Assert.Equal(3, back.Points.Count);
        Assert.Equal(0.6, back.Points[0].Y, 6);
        Assert.Equal(0.4, back.Points[1].X, 6);
        Assert.Equal(0.1, back.Points[1].Y, 6);
        Assert.Equal(0.5, back.Points[2].Y, 6);
    }
}
