using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Serialization;

/// <summary>
/// Writes an atom's symbol by its enum NAME and reads it back (ruling A17: the
/// atom holds the enum VALUE; the name is what the file carries, because a name
/// survives a renumbering of the vocabulary and a number does not).
/// <para>
/// This exists rather than leaning on the shared JsonStringEnumConverter because
/// that one THROWS on a name it does not know, which would refuse a whole
/// composition over a single atom — and the ZySymbol vocabulary is under revision
/// by hand. An unknown name resolves to Undefined and is reported instead, the
/// same rule the idiom attributes' DTO boundary follows.
/// </para>
/// </summary>
public sealed class ZySymbolJsonConverter : JsonConverter<ZySymbol>
{
    public override ZySymbol Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // A number is accepted for robustness only; nothing writes one.
        if (reader.TokenType == JsonTokenType.Number)
            return (ZySymbol)reader.GetInt32();

        return CompositionMapper.ParseSymbol(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, ZySymbol value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

/// <summary>
/// Writes an attribute's type by its enum NAME and reads it back (his ruling
/// 2026-10-22: one type per attribute, a compile-time enum). Like
/// <see cref="ZySymbolJsonConverter"/>, it exists because the shared
/// JsonStringEnumConverter THROWS on a name it does not know, and the type
/// list is not complete and will be revised: a name the enum no longer
/// holds reads back as Undefined and is reported, rather than refusing the file.
/// <para>
/// Files written before 2026-10-22 carry a "categoryMembership" list of slot
/// indices instead; no property reads it any more, so it is passed over and the
/// attribute loads as Undefined. The slots never had meanings, so nothing is lost.
/// </para>
/// </summary>
public sealed class AttributeTypeJsonConverter : JsonConverter<AttributeType>
{
    public override AttributeType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // A number is accepted for robustness only; nothing writes one.
        if (reader.TokenType == JsonTokenType.Number)
            return (AttributeType)reader.GetInt32();

        return CompositionMapper.ParseAttributeType(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, AttributeType value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

/// <summary>
/// Writes an attribute's time shape by its enum NAME and reads it back (ruling D456).
/// Attached to <see cref="ZyAttribute.TimeShape"/> itself, so it holds in every store
/// that writes attributes whole — compositions, form templates, the system palettes,
/// the undo snapshots — whatever converters their options list. The shared
/// JsonStringEnumConverter THROWS on a name it does not know, and D456 retired ten of
/// the names files hold (ArcUp, Flat, …): such a name reads back as no shape, which
/// the attribute takes as a Curve still to be drawn, rather than refusing the file.
/// </summary>
public sealed class TimeShapeJsonConverter : JsonConverter<BasicCurveShape?>
{
    public override BasicCurveShape? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        // A number is accepted for robustness only; nothing writes one.
        if (reader.TokenType == JsonTokenType.Number)
        {
            int n = reader.GetInt32();
            return Enum.IsDefined(typeof(BasicCurveShape), n) ? (BasicCurveShape)n : null;
        }
        string? name = reader.GetString();
        return Enum.TryParse<BasicCurveShape>(name, ignoreCase: false, out var shape)
               && Enum.IsDefined(shape)
            ? shape
            : null;
    }

    public override void Write(Utf8JsonWriter writer, BasicCurveShape? value, JsonSerializerOptions options)
    {
        if (value is { } shape) writer.WriteStringValue(shape.ToString());
        else writer.WriteNullValue();
    }
}

/// <summary>
/// Reads a sketch attribute, upgrading the shape saved before ruling A18 was
/// built.
/// <para>
/// A18: what a sketch section carries — in an upper-portion lane or in its
/// bottom lane — is the WHOLE attribute. Before it was built, those places held
/// a bare <see cref="Atom"/>, so an older .zycomp records an object with a
/// "symbol" and no atom list where an attribute now stands. Such a record is
/// read as one atom and becomes an attribute holding that single atom. Its Name
/// is left empty, because an atom carries no name of its own and inventing one
/// would fabricate the identity the name is (the surface falls back to the
/// atom's symbol for display).
/// </para>
/// <para>
/// Writing is always the current shape. Both directions otherwise delegate to
/// the ordinary serializer, so a property added to ZyAttribute later needs no
/// change here.
/// </para>
/// </summary>
public sealed class ZyAttributeJsonConverter : JsonConverter<ZyAttribute>
{
    // The same options minus this converter, so delegating cannot re-enter it.
    // Keyed by the options instance the serializer handed us, which is created
    // once per file service.
    private static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> Delegated = new();

    public override ZyAttribute Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return new ZyAttribute();

        if (!HasProperty(root, "atoms") && HasProperty(root, "symbol"))
        {
            var atom = root.Deserialize<Atom>(options) ?? new Atom();
            return new ZyAttribute { Atoms = new List<Atom> { atom } };
        }

        return root.Deserialize<ZyAttribute>(WithoutSelf(options)) ?? new ZyAttribute();
    }

    public override void Write(Utf8JsonWriter writer, ZyAttribute value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, WithoutSelf(options));

    /// <summary>
    /// Case-insensitive so the check holds whatever property naming policy the
    /// options carry (the composition file writes camelCase).
    /// </summary>
    private static bool HasProperty(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static JsonSerializerOptions WithoutSelf(JsonSerializerOptions options) =>
        Delegated.GetValue(options, source =>
        {
            var copy = new JsonSerializerOptions(source);
            for (int i = copy.Converters.Count - 1; i >= 0; i--)
            {
                if (copy.Converters[i] is ZyAttributeJsonConverter) copy.Converters.RemoveAt(i);
            }
            return copy;
        });
}
