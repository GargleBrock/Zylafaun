using System.Collections.Generic;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// One atom: a ZySymbol paired with a value. The value may be empty, and when
    /// it is, the atom's value is the symbol itself (a bare symbol is an atom whose
    /// value is itself). The value is held as invariant-culture text, so nothing
    /// here has to interpret it.
    ///
    /// An atom carries NO name of its own: the Name is a fixed property of the
    /// attribute holding it, and two atoms sharing a symbol are told apart by
    /// their value type and value.
    ///
    /// (Formerly SketchAttribute; renamed 2026-07-12 for the redefined model — an
    /// attribute is a list of one or more atoms.)
    /// </summary>
    public class Atom
    {
        /// <summary>
        /// The symbol itself — the ZySymbol enum value (ruling A17), never name
        /// text: the name is display and is derivable from the enum. Save files
        /// still write the symbol by its enum NAME, which is renumber-proof; that
        /// conversion belongs to the serialization boundary, not here.
        /// </summary>
        public ZySymbol Symbol { get; set; } = ZySymbol.Undefined;

        /// <summary>
        /// "Asset" | "int64" | "int64Range" | "double" | "doubleRange" | "boolean" |
        /// "Symbol" | "String" (his names and order of 2026-11-04, D442); null = a bare
        /// symbol carrying no value. The names before D442 — "Integer",
        /// "FloatingPoint", "Boolean", "dblRange" — are read from older files and
        /// put into the new spelling here, so nothing saved reads differently.
        /// </summary>
        public string? ValueType
        {
            get => _valueType;
            set => _valueType = CanonicalValueType(value);
        }
        private string? _valueType;

        /// <summary>The D442 spelling of a value type name written before D442.</summary>
        public static string? CanonicalValueType(string? name) => name switch
        {
            "Integer" => "int64",
            "FloatingPoint" => "double",
            "Boolean" => "boolean",
            "dblRange" => "doubleRange",
            _ => name,
        };

        /// <summary>
        /// The carried value as invariant-culture text; null when bare. A range
        /// type writes both ends as "[a, b]". An Asset writes the picked asset's
        /// serialized data, so the atom owns a copy rather than pointing at the
        /// asset it was taken from — later edits to that asset do not reach here.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// For an Asset value, the picked asset's name at the time it was copied.
        /// Value holds that asset's data, which is not readable, so the name is
        /// stored beside it for display. Null for every other value type.
        /// </summary>
        public string? AssetName { get; set; }

        /// <summary>
        /// For an Asset value, the AssetCategory name the copy was taken from
        /// ("Meters", "Cadences", "Melodies", "Rhythms", "CounterpointAgents").
        /// It says what the data in Value is. Null for every other value type.
        /// </summary>
        public string? AssetKind { get; set; }

        /// <summary>
        /// The atom's own time shape (D456 first amendment, his words 2026-11-29: "one or
        /// more of its atoms have time shapes"): None, Constant or Curve. None unless the
        /// attribute's time shapes are on its atoms (<see cref="TimeShapeTarget.Atoms"/>);
        /// an attribute with a time shape of its own has none on any atom. Written by NAME.
        /// A Curve carries a range (int64Range or doubleRange), the range its curve's
        /// height is scaled into, as the attribute's own Curve does (D456).
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<BasicCurveShape>))]
        public BasicCurveShape TimeShape { get; set; } = BasicCurveShape.None;

        /// <summary>
        /// The drawn curve of an atom whose <see cref="TimeShape"/> is a Curve, in
        /// proportions of the span it applies to, as the attribute's own
        /// (<see cref="ZyAttribute.TimeCurve"/>); null until drawn.
        /// </summary>
        public TimeCurve? TimeCurve { get; set; }

        /// <summary>The symbol's readable name — display text, derived from the enum.</summary>
        public string SymbolName => Symbol.ToString();

        /// <summary>
        /// The atom's value. When no value is stored, the value is the symbol
        /// itself — a bare symbol is an atom whose value is itself.
        /// </summary>
        public string EffectiveValue => string.IsNullOrEmpty(Value) ? SymbolName : Value;

        /// <summary>
        /// Palette/tooltip display: "Symbol" or "Symbol: value". An Asset shows the
        /// asset's name — its Value is serialized data, far too long to display.
        /// </summary>
        public string DisplayText => (ValueType switch
        {
            null => SymbolName,
            "Asset" => $"{SymbolName}: {AssetName}",
            _ => $"{SymbolName}: {Value}",
        }) + ShapeSuffix;

        /// <summary>The atom's time shape after its value (D456 first amendment): nothing for None.</summary>
        private string ShapeSuffix => TimeShape switch
        {
            BasicCurveShape.Constant => " — Constant",
            BasicCurveShape.Curve => TimeCurve != null ? " — Curve, drawn" : " — Curve",
            _ => "",
        };

        /// <summary>
        /// Palette entries are prototypes; every drop onto a section places an
        /// independent copy.
        /// </summary>
        public Atom Clone() => new()
        {
            Symbol = Symbol,
            ValueType = ValueType,
            Value = Value,
            AssetName = AssetName,
            AssetKind = AssetKind,
            TimeShape = TimeShape,
            TimeCurve = TimeCurve?.Clone(),
        };

        /// <summary>
        /// True when the two atoms hold the same content: symbol, value type, value, the
        /// asset fields, time shape and drawn curve.
        /// </summary>
        public bool SameContentAs(Atom other) =>
            other is not null
            && Symbol == other.Symbol
            && ValueType == other.ValueType
            && Value == other.Value
            && AssetName == other.AssetName
            && AssetKind == other.AssetKind
            && TimeShape == other.TimeShape
            && SameCurve(TimeCurve, other.TimeCurve);

        private static bool SameCurve(TimeCurve? a, TimeCurve? b)
        {
            if (a is null || b is null) return a is null && b is null;
            if (a.Points.Count != b.Points.Count) return false;
            for (int i = 0; i < a.Points.Count; i++)
            {
                var p = a.Points[i];
                var q = b.Points[i];
                if (p.X != q.X || p.Y != q.Y || p.CurvedToNext != q.CurvedToNext) return false;
            }
            return true;
        }
    }
}
