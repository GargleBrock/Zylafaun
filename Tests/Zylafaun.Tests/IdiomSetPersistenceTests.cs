using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Round-trip coverage for the composition's idiom set (rulings D160/D161):
    /// the three named idiom-ID records survive save and load whole — names,
    /// idioms, styles, weights and each ID's own attributes — and a file written
    /// before the set existed loads its single Foundation idiom as ID α.
    /// </summary>
    public class IdiomSetPersistenceTests
    {
        private static ZyAttribute MakeAttribute(string name) => new()
        {
            Name = name,
            TimeShape = BasicCurveShape.None,
            Atoms = [new Atom { Symbol = ZySymbol.Melody, Value = "test" }],
        };

        [Fact]
        public void IdiomSet_RoundTrips_NamesStylesWeightsAndAttributes()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);

            var alpha = comp.Idioms[0];
            alpha.Idiom = IdiomDefaults.DefaultCMajorLike();
            alpha.Name = "Cathedral";
            alpha.StyleName = "Gregorian";
            alpha.Weight = 0.9;
            alpha.CreatedAt = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc);
            alpha.Attributes.Add(MakeAttribute("Alpha Attr"));

            // γ deliberately: β stays free, proving a record lands on its own ID
            // rather than on the next free one.
            var gamma = comp.Idioms[2];
            gamma.Idiom = IdiomDefaults.DefaultCMajorLike();
            gamma.Name = "Cloister";
            gamma.StyleName = "Gregorian";   // same style as α — legal since D160
            gamma.Weight = 0.4;
            gamma.CreatedAt = new DateTime(2026, 8, 2, 0, 0, 0, DateTimeKind.Utc);
            gamma.Attributes.Add(MakeAttribute("Gamma Attr"));

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var a = restored.Idioms[0];
            Assert.True(a.IsAssigned);
            Assert.Equal("Cathedral", a.Name);
            Assert.Equal("Gregorian", a.StyleName);
            Assert.Equal(0.9, a.Weight, 3);
            Assert.Equal(alpha.CreatedAt, a.CreatedAt);
            Assert.Equal(1, a.Order);                      // recomputed: heavier = 1
            Assert.Equal("Alpha Attr", Assert.Single(a.Attributes).Name);
            // .ToArray(): ImmutableArray's own Equals is reference equality of the
            // backing array, so equal contents would still "differ" without it.
            Assert.Equal(comp.Idioms[0].Idiom!.PitchClassSet.ToArray(), a.Idiom!.PitchClassSet.ToArray());
            Assert.Equal(comp.Idioms[0].Idiom!.SystemKind, a.Idiom!.SystemKind);

            Assert.False(restored.Idioms[1].IsAssigned);   // β stayed free

            var g = restored.Idioms[2];
            Assert.True(g.IsAssigned);
            Assert.Equal("Cloister", g.Name);
            Assert.Equal(2, g.Order);
            var gAttr = Assert.Single(g.Attributes);
            Assert.Equal("Gamma Attr", gAttr.Name);
            Assert.Equal("test", gAttr.Atoms.Single().Value);
        }

        [Fact]
        public void LegacyFile_NoIdiomSetBlock_LoadsFoundationIdiomAsAlpha()
        {
            // ApplyInitData registers the single global Foundation IdiomResource the
            // way every pre-D160 composition stored its idiom.
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            comp.ApplyInitData(comp.ToInitData());

            var file = CompositionMapper.ToFileDto(comp);
            // Simulate a file written before 2026-08-12: no idiom-set block.
            file.Composition.IdiomSet = null;

            var restored = CompositionMapper.FromFileDto(file);

            var a = restored.Idioms[0];
            Assert.True(a.IsAssigned);
            // The derived legacy name is the base idiom's readable name. The default
            // C-major-like idiom every legacy init stored carries Syntax.Tonality,
            // so that is the name such a file's α takes.
            Assert.Equal("Tonality", a.Name);
            Assert.Equal(string.Empty, a.StyleName);       // never recorded — stays empty
            Assert.Equal(1, a.Order);
            Assert.False(restored.Idioms[1].IsAssigned);
            Assert.False(restored.Idioms[2].IsAssigned);
        }

        [Fact]
        public void EmptyIdiomSet_WritesNoBlock_AndLoadsEmptyWhenNoLegacyResource()
        {
            // A bare composition (no ApplyInitData) has no Foundation idiom resource
            // and nothing assigned: the file carries no block and loads an empty set.
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);

            var file = CompositionMapper.ToFileDto(comp);
            Assert.Null(file.Composition.IdiomSet);

            var restored = CompositionMapper.FromFileDto(file);
            Assert.False(restored.Idioms.AnyAssigned);
        }
    }
}
