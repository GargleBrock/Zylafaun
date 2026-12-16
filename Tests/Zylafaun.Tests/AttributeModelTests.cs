using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for the redefined attribute model: an Atom (a ZySymbol paired with
/// a value, where an empty value means the symbol itself), a ZyAttribute (a list
/// of atoms plus its fixed properties — Name, attribute type, and time
/// shape). The Clone paths must be deep and
/// independent — copy-not-link.
/// </summary>
public class AttributeModelTests
{
    [Fact]
    public void Atom_EmptyValueIsTheSymbolItself()
    {
        Assert.Equal("Phrase", new Atom { Symbol = ZySymbol.Phrase }.EffectiveValue);
        Assert.Equal("96", new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = "96" }.EffectiveValue);
    }

    [Fact]
    public void ANewAttributeTypeIsUndefined() =>
        Assert.Equal(AttributeType.Undefined, new ZyAttribute().AttributeType);

    [Fact]
    public void AnUnknownTypeNameReadsAsUndefined()
    {
        Assert.Equal(AttributeType.Undefined, Zylafaun.Services.Serialization.CompositionMapper.ParseAttributeType("NoSuchType"));
        Assert.Equal(AttributeType.Undefined, Zylafaun.Services.Serialization.CompositionMapper.ParseAttributeType(null));
        Assert.Equal(AttributeType.Undefined, Zylafaun.Services.Serialization.CompositionMapper.ParseAttributeType("Undefined"));
    }

    [Fact]
    public void ZyAttribute_CloneIsDeepAndIndependent()
    {
        var attr = new ZyAttribute
        {
            Name = "Cadence_1",
            TimeShape = BasicCurveShape.Curve,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Cadence },
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = "96" },
            },
        };
        attr.AttributeType = AttributeType.Cadences;

        var copy = attr.Clone();
        Assert.Equal(BasicCurveShape.Curve, copy.TimeShape);
        copy.Name = "Cadence_2";
        copy.TimeShape = BasicCurveShape.Constant;
        copy.Atoms[1].Value = "120";
        copy.AttributeType = AttributeType.RhythmicCells;

        // The original is untouched — editing a copy never reaches it.
        Assert.Equal("Cadence_1", attr.Name);
        Assert.Equal(BasicCurveShape.Curve, attr.TimeShape);
        Assert.Equal("96", attr.Atoms[1].Value);
        Assert.Equal(AttributeType.Cadences, attr.AttributeType);
    }
}
