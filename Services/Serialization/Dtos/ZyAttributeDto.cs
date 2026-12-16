using System.Collections.Generic;

namespace Zylafaun.Services.Serialization.Dtos;

/// <summary>
/// One saved attribute: its name, its atoms, and its fixed properties. The whole
/// attribute is written, not just its name, so what is read back is the attribute
/// itself rather than a label that has lost its content.
/// </summary>
public class ZyAttributeDto
{
    /// <summary>The attribute's identity.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Its own symbol, its primary semantic (D533 first amendment), by enum NAME. Null
    /// when it has none: files written before 2026-11-19 carry none, and read back as
    /// Undefined.
    /// </summary>
    public string? PrimarySymbol { get; set; }

    /// <summary>
    /// The attribute's own value (D533 second amendment), written as an atom's is: its
    /// value type, the value, and for an Asset its name and category. All null when it
    /// carries none, and absent from every file written before 2026-12-15, which reads
    /// back as no value and is correct.
    /// </summary>
    public string? ValueType { get; set; }

    public string? Value { get; set; }

    public string? AssetName { get; set; }

    public string? AssetKind { get; set; }

    /// <summary>The atoms that modify, parameterize or contextualize it, in order.</summary>
    public List<AtomDto> Atoms { get; set; } = [];

    /// <summary>
    /// The time shape's enum NAME, not its number, so inserting a shape into the enum
    /// cannot silently repoint a saved attribute at a different one. Null when unset.
    /// </summary>
    public string? TimeShape { get; set; }

    /// <summary>
    /// A drawn time shape (D450): the anchors in proportions of the span, in order.
    /// Null when the attribute has none (a fixed shape, or a shape still to be drawn
    /// when the attribute is applied); files written before D450 carry none.
    /// </summary>
    public List<TimeCurvePointDto>? TimeCurve { get; set; }

    /// <summary>
    /// Its one attribute type's enum NAME (2026-10-22), for the same reason as the time
    /// shape. Null reads as Undefined. Files written before then carry a
    /// "categories" list of slot indices instead, which nothing reads any more.
    /// </summary>
    public string? AttributeType { get; set; }
}

/// <summary>One anchor of a drawn time shape (D450): place across the span and height,
/// both 0..1, and whether the stretch leaving it is curved.</summary>
public class TimeCurvePointDto
{
    public double X { get; set; }
    public double Y { get; set; }
    public bool CurvedToNext { get; set; }
}

/// <summary>One saved atom: a symbol, optionally carrying one typed value.</summary>
public class AtomDto
{
    public string Symbol { get; set; } = "";

    /// <summary>Null when the atom is bare — the symbol itself, carrying no value.</summary>
    public string? ValueType { get; set; }

    public string? Value { get; set; }

    /// <summary>
    /// An Asset value's display name and the category its data came from. Both null
    /// for every other value type; both absent from every file written before the
    /// Asset value type existed, which reads back as null and is correct.
    /// </summary>
    public string? AssetName { get; set; }

    public string? AssetKind { get; set; }

    /// <summary>
    /// The atom's own time shape by NAME (D456 first amendment): "Constant" or "Curve".
    /// Null for None, and absent from every file written before 2026-11-29, which reads
    /// back as None and is correct.
    /// </summary>
    public string? TimeShape { get; set; }

    /// <summary>The atom's drawn curve, as the attribute's own; null until drawn.</summary>
    public List<TimeCurvePointDto>? TimeCurve { get; set; }
}
