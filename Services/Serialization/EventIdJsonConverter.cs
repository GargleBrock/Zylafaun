using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;

namespace Zylafaun.Services.Serialization;

/// <summary>
/// Reads and writes an event's ID in a composition file as a number (a ulong since
/// 2026-11-05, D448; its composition's sequential number since that evening, D448
/// first amendment). A file saved before then holds a 36-character text ID in the same
/// place; that text is not a number, so it reads as no ID, and the file, which carries
/// no next number either, is numbered afresh on load. Nothing in a file refers to an
/// event by its ID, so no link is lost.
/// </summary>
public sealed class EventIdJsonConverter : JsonConverter<ulong?>
{
    public override ulong? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetUInt64(out var number) && number != ChannelEvent.NoEventId ? number : null;
            case JsonTokenType.String:
                return ulong.TryParse(reader.GetString(), out var parsed) && parsed != ChannelEvent.NoEventId ? parsed : null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, ulong? value, JsonSerializerOptions options)
    {
        if (value is ulong id) writer.WriteNumberValue(id);
        else writer.WriteNullValue();
    }
}
