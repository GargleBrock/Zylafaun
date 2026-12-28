using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// One attribute: its own symbol — its primary semantic — plus a list of zero or
    /// more <see cref="Atom"/>s that modify, parameterize or contextualize it, and the
    /// fixed properties of the attribute itself — a string Name that is its identity,
    /// its one attribute type, and its time shape. The fixed properties are not atoms;
    /// only the atoms form the list.
    ///
    /// D533 first amendment (his words 2026-11-19: "the list is not generally the
    /// attribute. It may be a modifier, a parameter or contextualization of the primary
    /// semantic which is the attribute symbol"). This restores ruling A6's carrying
    /// symbol, which the A7 object model had dropped: A6's BARE attribute is the symbol
    /// alone ("the symbol is the whole message"); its CONSTRUCTED attribute is the
    /// symbol carrying a flat list of bare or valued items — the atoms.
    ///
    /// The concept is called "attribute" everywhere in the UI and in discussion; the
    /// code type is named ZyAttribute because C# reserves the name Attribute for
    /// System.Attribute (the base type of every bracketed [Attribute]).
    /// </summary>
    public class ZyAttribute
    {
        /// <summary>
        /// The attribute's own symbol: its primary semantic (D533 first amendment).
        /// Undefined only for an attribute saved before 2026-11-19 or assembled in code;
        /// such an attribute is its atoms alone, as every attribute was before. Written by
        /// NAME in every store. Its value, if it carries one, is in
        /// <see cref="ValueType"/> and <see cref="Value"/> (D533 second amendment).
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(Zylafaun.Services.Serialization.ZySymbolJsonConverter))]
        public ZySymbol PrimarySymbol { get; set; } = ZySymbol.Undefined;

        // ── The attribute's own value (D533 second amendment) ─────────────────
        //
        // His words 2026-12-15: "The attribute column needs a "Carries a value"
        // checkbox, a value type dropdown list, and the value fields that the atom has."
        // Until then the attribute carried no value ("values ride on the atoms", D533
        // first amendment). The four fields are the atom's own, with the same meanings
        // (see Atom): a null ValueType is an attribute carrying no value.

        /// <summary>
        /// The kind of value the attribute carries, by the atom's names (D442):
        /// "Asset", "int64", "int64Range", "double", "doubleRange", "boolean", "Symbol",
        /// "String". Null when it carries none.
        /// </summary>
        public string? ValueType
        {
            get => _valueType;
            set => _valueType = Atom.CanonicalValueType(value);
        }
        private string? _valueType;

        /// <summary>The carried value as invariant-culture text, written as an atom's is
        /// (a range as "[a, b]", an Asset as the copied asset's data); null when none.</summary>
        public string? Value { get; set; }

        /// <summary>For an Asset value, the asset's name when it was copied; null otherwise.</summary>
        public string? AssetName { get; set; }

        /// <summary>For an Asset value, the asset category the copy was taken from; null otherwise.</summary>
        public string? AssetKind { get; set; }

        /// <summary>True when the attribute carries a value of its own.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool CarriesValue => ValueType != null;

        /// <summary>The attribute's own value as a surface shows it: the asset's name for an
        /// Asset, the value otherwise; null when it carries none.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string? ValueText => ValueType switch
        {
            null => null,
            "Asset" => AssetName,
            _ => Value,
        };

        /// <summary>
        /// The value an attribute carries while its curve modulates its atoms (D456
        /// seventh amendment, his words 2026-12-15: "if t-delta domain is set to Both, the
        /// attribute values are constrained as described", the description being the
        /// sixth amendment's "a floating point domain extent of 0.0 to 1.0"): a
        /// doubleRange from 0.0 to 1.0, nothing else.
        /// </summary>
        public const string ModulationValueType = "doubleRange";

        /// <summary>The value of <see cref="ModulationValueType"/>, as a range is written.</summary>
        public const string ModulationValue = "[0, 1]";

        /// <summary>
        /// The atoms that modify, parameterize or contextualize the primary symbol —
        /// zero or more. Each atom is a ZySymbol paired with a value (an empty value
        /// means the symbol itself).
        /// </summary>
        public List<Atom> Atoms { get; set; } = new();

        /// <summary>
        /// The attribute's identity: a name the global name registry keeps unique
        /// across the whole app. Any change to an atom's value makes a distinct
        /// attribute, which takes its own unique name.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// The one type this attribute belongs to (his ruling 2026-10-22, D394, which
        /// replaced the 64-slot membership bits). An attribute not yet given a
        /// type is Undefined.
        /// </summary>
        public AttributeType AttributeType { get; set; } = AttributeType.Undefined;

        /// <summary>
        /// The attribute's time shape (ruling D456): None, Constant or Curve. A fixed
        /// property of every attribute, like Name and AttributeType; never an atom in the
        /// list. Null only for an attribute assembled in code or read from a sketch saved
        /// with one of the retired glyph shapes; it is then read as a Curve still to be
        /// drawn (<see cref="ShapeDefinedWhenApplied"/>). Read and written by
        /// <see cref="Zylafaun.Services.Serialization.TimeShapeJsonConverter"/> in every store, so a
        /// retired name never refuses a file.
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(Zylafaun.Services.Serialization.TimeShapeJsonConverter))]
        public BasicCurveShape? TimeShape { get; set; }

        /// <summary>
        /// The DRAWN curve of a <see cref="BasicCurveShape.Curve"/> time shape (rulings
        /// D450, D456): drawn in the function lane, in proportions of the span it applies
        /// to. Null until drawn: the shape is then defined when the attribute is applied to
        /// a span in the sketch ("A shape does not have to be defined at the time the asset
        /// it belongs to is created, but in that case, it's defined once the asset is
        /// applied").
        /// </summary>
        public TimeCurve? TimeCurve { get; set; }

        /// <summary>True while the time shape is a Curve (or not given) and no curve has
        /// been drawn: the curve waits to be drawn when the attribute is applied (D450,
        /// D456).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool ShapeDefinedWhenApplied =>
            TimeCurve == null && TimeShape is null or BasicCurveShape.Curve;

        /// <summary>True when the asset has a curve to edit: its time shape is a Curve (or
        /// not given), or a curve has been drawn. Only such an asset opens a function lane
        /// in the sketch (D461); one shaped None or Constant has no lane.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool HasCurve =>
            TimeCurve != null || TimeShape is null or BasicCurveShape.Curve;

        /// <summary>
        /// What carries this attribute's time shapes (D456 first amendment; sixth
        /// amendment for Both), read from what is set: when any atom has a time shape,
        /// Both if the attribute's own shape is a Curve (or a curve is drawn), Atoms
        /// otherwise; with no atom shaped, Attribute when the attribute's own shape is
        /// Constant or Curve, or a curve is drawn, or no shape is given (a Curve still to
        /// be drawn); otherwise None.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public TimeShapeTarget TimeShapeTarget =>
            Atoms.Any(a => a.TimeShape != BasicCurveShape.None)
                ? (TimeCurve != null || TimeShape == BasicCurveShape.Curve ? TimeShapeTarget.Both : TimeShapeTarget.Atoms)
            : TimeCurve != null || TimeShape is null or BasicCurveShape.Constant or BasicCurveShape.Curve
                ? TimeShapeTarget.Attribute
                : TimeShapeTarget.None;

        /// <summary>
        /// True when the attribute's own curve MODULATES its atoms (D456 sixth amendment,
        /// his words 2026-12-15: "if atoms have a time shape, then the attribute Time
        /// shape, if it has one, must have a floating point domain extent of 0.0 to 1.0
        /// and it necessarily modulates the values of all atoms T deltas
        /// simultaneously"): its time shapes are on Both.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool ModulatesAtoms => TimeShapeTarget == TimeShapeTarget.Both;

        /// <summary>
        /// The attribute's modulation at a place across its span (0 at the start, 1 at
        /// the end), from 0.0 to 1.0: the height of its own curve there, its lane's bottom
        /// 0.0 and its top 1.0, while it modulates its atoms (<see cref="ModulatesAtoms"/>);
        /// 1.0, which changes nothing, otherwise, and while the curve is still to be drawn.
        /// </summary>
        public double ModulationAt(double place)
        {
            if (!ModulatesAtoms || TimeCurve is not { IsValid: true } curve) return 1.0;
            var lane = TimeCurveLaneMapping.ToLaneCurve(curve);
            return Math.Clamp(lane.Evaluate(TimeCurveLaneMapping.PositionAt(place)), 0.0, 1.0);
        }

        /// <summary>
        /// A value of one of its time-shaped atoms at a place across the span, modulated
        /// (D456 sixth amendment): the atom's own value there multiplied by
        /// <see cref="ModulationAt"/>. 1.0 leaves the value as the atom's shape gives it;
        /// 0.0 makes it 0. The session's reading of "modulates", named in the ruling.
        /// </summary>
        public double ModulatedValueAt(double atomValue, double place) => atomValue * ModulationAt(place);

        /// <summary>
        /// The atoms whose curves are drawn in function lanes of their own (D456 fourth
        /// amendment): every atom whose own time shape is a Curve, while the attribute's
        /// time shapes are on its atoms or on Both; none otherwise. Each one's lane runs
        /// over the whole of the member the attribute is applied to, its bottom the low
        /// end of the range the atom carries and its top the high end; the curve's first
        /// and last values are set by dragging in the lane, never typed.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public IEnumerable<Atom> CurveAtoms =>
            TimeShapeTarget is TimeShapeTarget.Atoms or TimeShapeTarget.Both
                ? Atoms.Where(a => a.TimeShape == BasicCurveShape.Curve)
                : Enumerable.Empty<Atom>();

        /// <summary>
        /// True when opening the asset in the sketch shows at least one function lane
        /// (D461; D456 fourth amendment): its own curve (<see cref="HasCurve"/>) when its
        /// time shape is its own, a lane for each of its <see cref="CurveAtoms"/> when its
        /// time shapes are on its atoms, and both under Both (its own curve, 0.0 to 1.0,
        /// always has a lane there).
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool HasCurveLanes => TimeShapeTarget switch
        {
            TimeShapeTarget.Atoms => CurveAtoms.Any(),
            TimeShapeTarget.Both => true,
            _ => HasCurve,
        };

        /// <summary>
        /// The text that stands for this attribute on a surface showing it — its
        /// Name, which is its identity (ruling A18: a placed attribute displays the
        /// attribute's name, truncated as necessary by whatever draws it). An
        /// attribute entered through the definition control always has a name; the
        /// fallbacks cover an attribute assembled in code or upgraded from an older
        /// save file that carried no name.
        /// </summary>
        public string DisplayName =>
            Name.Length > 0 ? Name
            : PrimarySymbol != ZySymbol.Undefined ? PrimarySymbol.ToString()
            : Atoms.Count > 0 ? Atoms[0].SymbolName
            : "(unnamed)";

        /// <summary>How the attribute acts over time, in the words its description shows.</summary>
        public string TimeShapeText =>
            TimeShapeTarget == TimeShapeTarget.Atoms ? "on its atoms" : TimeShapeTarget == TimeShapeTarget.Both ? (TimeCurve != null ? "on its atoms, modulated by its own curve, drawn" : "on its atoms, modulated by its own curve, drawn when applied") : TimeCurve != null ? "Curve, drawn" : ShapeDefinedWhenApplied ? "Curve, drawn when applied" : TimeShape.ToString();

        /// <summary>
        /// Tooltip text: the attribute's name, its time shape, then one line per
        /// atom. This is where the atoms are readable without opening the attribute
        /// — the surface that opens on it is the attribute definition control.
        /// </summary>
        public string Description => string.Join("\n",
            new[]
            {
                DisplayName,
                $"Time shape: {TimeShapeText}",
            }.Concat(PrimarySymbol != ZySymbol.Undefined ? new[] { $"Symbol: {PrimarySymbol}" } : Array.Empty<string>())
             .Concat(CarriesValue ? new[] { $"Value: {ValueText}" } : Array.Empty<string>())
             .Concat(Atoms.Select(a => a.DisplayText)));

        /// <summary>
        /// A deep, independent copy — copy-not-link. Every atom is cloned, so
        /// editing the copy never affects the original.
        /// </summary>
        public ZyAttribute Clone() => new()
        {
            Name = Name,
            PrimarySymbol = PrimarySymbol,
            ValueType = ValueType,
            Value = Value,
            AssetName = AssetName,
            AssetKind = AssetKind,
            Atoms = Atoms.Select(a => a.Clone()).ToList(),
            AttributeType = AttributeType,
            TimeShape = TimeShape,
            TimeCurve = TimeCurve?.Clone(),
        };

        /// <summary>
        /// Takes over every property of another attribute, by copy, WITHOUT
        /// becoming a different object. An attribute edited on the definition
        /// control comes back as a new object; writing it in through here leaves
        /// the placed attribute where it stands — its lane, its time domain, and
        /// its position in a section's bottom lane are properties of the
        /// placement, not of the attribute, and must survive the edit.
        /// </summary>
        public void CopyFrom(ZyAttribute other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(other, this)) return;

            Name = other.Name;
            PrimarySymbol = other.PrimarySymbol;
            ValueType = other.ValueType;
            Value = other.Value;
            AssetName = other.AssetName;
            AssetKind = other.AssetKind;
            TimeShape = other.TimeShape;
            TimeCurve = other.TimeCurve?.Clone();
            Atoms = other.Atoms.Select(a => a.Clone()).ToList();
            AttributeType = other.AttributeType;
        }

        /// <summary>
        /// The attribute's full-content hash (ruling A20): SHA-256 over the Name,
        /// TimeShape, attribute type, and every atom in stored list order —
        /// symbol, value type, value, and the asset-copy fields. Two attributes are
        /// content-identical exactly when these codes match; any edit changes it.
        /// Used for equality, uniqueness/duplicate detection, and the D9 search for
        /// an identical attribute set. Never stored — recomputed on every call.
        /// </summary>
        public string ComputeContentHash() => ComputeHash(includeValues: true);

        /// <summary>
        /// The attribute's recognition hash (ruling A20): the same procedure WITHOUT
        /// the atoms' values, so it is unchanged while values are tuned. A
        /// recognizing process matches on this code and reads current values out of
        /// the recognized attribute itself. Never stored — recomputed on every call.
        /// </summary>
        public string ComputeRecognitionHash() => ComputeHash(includeValues: false);

        private string ComputeHash(bool includeValues)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                // v2: the one attribute type replaced the membership set (2026-10-22).
                writer.Write("ZyAttributeHash v2");
                // The mode byte keeps the two hashes distinct even for an attribute
                // of all-bare atoms, where omitting values removes nothing.
                writer.Write(includeValues);

                writer.Write(Name);
                writer.Write(TimeShape.HasValue);
                if (TimeShape.HasValue) writer.Write((int)TimeShape.Value);
                // A drawn curve is part of the shape (D450). Written only when present,
                // so the hash of every attribute without one is what it was.
                if (TimeCurve != null)
                {
                    writer.Write("TimeCurve");
                    TimeCurve.WriteHash(writer);
                }

                // The enum's integer, as for the atoms' symbols below: the hash is
                // never stored, so it need not be renumber-proof.
                writer.Write((int)AttributeType);

                // The primary symbol (D533 first amendment) is part of identity and of
                // recognition alike — it is what a recognizing process matches on first.
                // Written only when given, so the hash of every attribute without one is
                // what it was.
                if (PrimarySymbol != ZySymbol.Undefined)
                {
                    writer.Write("PrimarySymbol");
                    writer.Write((int)PrimarySymbol);
                }

                // The attribute's own value (D533 second amendment), as an atom's is
                // written: its type and the asset kind in both hashes, the value and the
                // asset's name in the content hash only. Written only when it carries
                // one, so the hash of every attribute without is what it was.
                if (CarriesValue)
                {
                    writer.Write("AttributeValue");
                    WriteNullable(writer, ValueType);
                    WriteNullable(writer, AssetKind);
                    if (includeValues)
                    {
                        WriteNullable(writer, Value);
                        WriteNullable(writer, AssetName);
                    }
                }

                // Atoms are written in stored list order: order is part of identity
                // (A20 — whether order is significant belongs to the consumer, so
                // the hash must not erase it).
                writer.Write(Atoms.Count);
                foreach (var atom in Atoms)
                {
                    // The enum's integer: the symbol IS the enum value (A17). The
                    // hash is never stored, so it need not be renumber-proof the
                    // way the save file is.
                    writer.Write((int)atom.Symbol);
                    WriteNullable(writer, atom.ValueType);
                    // AssetKind says what the carried data IS — type information,
                    // so it belongs to both hashes. AssetName and Value are content.
                    WriteNullable(writer, atom.AssetKind);
                    if (includeValues)
                    {
                        WriteNullable(writer, atom.Value);
                        WriteNullable(writer, atom.AssetName);
                    }
                    // The atom's own time shape (D456 first amendment). Written only
                    // when it has one, so the hash of every atom without is what it was.
                    if (atom.TimeShape != BasicCurveShape.None || atom.TimeCurve != null)
                    {
                        writer.Write("AtomTimeShape");
                        writer.Write((int)atom.TimeShape);
                        writer.Write(atom.TimeCurve != null);
                        atom.TimeCurve?.WriteHash(writer);
                    }
                }
            }
            return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
        }

        // BinaryWriter length-prefixes every string, so adjacent fields can never
        // blur together; the flag distinguishes null from empty.
        private static void WriteNullable(BinaryWriter writer, string? text)
        {
            writer.Write(text is not null);
            if (text is not null) writer.Write(text);
        }
    }
}
