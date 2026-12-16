using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for ruling A20: a ZyAttribute carries two derived SHA-256 hash codes.
/// The content hash covers everything and changes on any edit; the recognition
/// hash omits the atoms' values and survives value tuning. Atom order affects
/// BOTH (order significance belongs to the consumer, so the hash must not erase
/// it). Neither hash is stored — both are recomputed on every call.
/// </summary>
public class ZyAttributeHashTests
{
    private static ZyAttribute MakeAttribute()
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
        return attr;
    }

    [Fact]
    public void IdenticalContent_ProducesIdenticalHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        Assert.Equal(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.Equal(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void HashesAre256BitLowercaseHex()
    {
        var attr = MakeAttribute();
        Assert.Matches("^[0-9a-f]{64}$", attr.ComputeContentHash());
        Assert.Matches("^[0-9a-f]{64}$", attr.ComputeRecognitionHash());
    }

    [Fact]
    public void ContentAndRecognitionHashes_DifferEvenWhenAllAtomsAreBare()
    {
        var attr = new ZyAttribute
        {
            Name = "Marker",
            TimeShape = BasicCurveShape.Constant,
            Atoms = { new Atom { Symbol = ZySymbol.Phrase } },
        };
        Assert.NotEqual(attr.ComputeContentHash(), attr.ComputeRecognitionHash());
    }

    [Fact]
    public void ValueChange_ChangesContentHash_NotRecognitionHash()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.Atoms[1].Value = "120";

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.Equal(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void AtomReorder_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        (b.Atoms[0], b.Atoms[1]) = (b.Atoms[1], b.Atoms[0]);

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void NameChange_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.Name = "Cadence_2";

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void TimeShapeChange_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.TimeShape = BasicCurveShape.Constant;

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void AttributeTypeChange_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.AttributeType = AttributeType.RhythmicCells;

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void AddingAnAtom_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "String", Value = "Dorian" });

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void ValueTypeChange_ChangesBothHashes()
    {
        var a = MakeAttribute();
        var b = MakeAttribute();
        b.Atoms[1].ValueType = "FloatingPoint";

        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void AssetKindIsStructural_AssetNameAndDataAreContent()
    {
        // AssetKind says what the carried data IS — it belongs to both hashes.
        // AssetName and the serialized data are content only.
        var a = MakeAttribute();
        var b = MakeAttribute();
        a.Atoms[0] = new Atom
        {
            Symbol = ZySymbol.Melody, ValueType = "Asset", AssetKind = "Melodies",
            AssetName = "Kyrie_3", Value = "{serialized}",
        };
        b.Atoms[0] = new Atom
        {
            Symbol = ZySymbol.Melody, ValueType = "Asset", AssetKind = "Melodies",
            AssetName = "Kyrie_4", Value = "{other-serialized}",
        };
        Assert.Equal(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
        Assert.NotEqual(a.ComputeContentHash(), b.ComputeContentHash());

        b.Atoms[0].AssetKind = "Rhythms";
        Assert.NotEqual(a.ComputeRecognitionHash(), b.ComputeRecognitionHash());
    }

    [Fact]
    public void CloneHashesEqualTheOriginal()
    {
        var attr = MakeAttribute();
        var copy = attr.Clone();
        Assert.Equal(attr.ComputeContentHash(), copy.ComputeContentHash());
        Assert.Equal(attr.ComputeRecognitionHash(), copy.ComputeRecognitionHash());
    }
}
