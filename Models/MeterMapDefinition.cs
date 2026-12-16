using System.Text.Json.Serialization;

namespace Zylafaun.Models
{
    /// <summary>
    /// Defines a reusable meter accent map that can be stored and retrieved.
    /// Combines a time signature with its associated beat map.
    /// </summary>
    public sealed class MeterMapDefinition
    {
        /// <summary>
        /// Unique identifier for this meter map (auto-generated or user-provided).
        /// </summary>
        [JsonPropertyName("id")]
        public string Id { get; init; } = string.Empty;

        /// <summary>
        /// Human-readable name describing this meter map.
        /// Examples: "4-4_Standard", "6-8_Compound", "5-4_2plus3"
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Time signature (numerator/denominator).
        /// </summary>
        [JsonPropertyName("signature")]
        public TimeSignature Signature { get; init; }

        /// <summary>
        /// Meter instance containing the beat map.
        /// </summary>
        [JsonPropertyName("meter")]
        public ZyMeter? Meter { get; init; }

        /// <summary>
        /// Optional description of grouping for irregular meters.
        /// Example: "2+3" for 5/4, "3+4" for 7/8
        /// </summary>
        [JsonPropertyName("grouping")]
        public string? Grouping { get; init; }

        /// <summary>
        /// Meter type classification.
        /// </summary>
        [JsonPropertyName("meterType")]
        public MeterType Type { get; init; }

        /// <summary>
        /// Timestamp when this map was created.
        /// </summary>
        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

        /// <summary>
        /// Optional user notes about this meter map.
        /// </summary>
        [JsonPropertyName("notes")]
        public string? Notes { get; init; }

        public MeterMapDefinition()
        {
        }

        public MeterMapDefinition(
            string id,
            string name,
            TimeSignature signature,
            ZyMeter meter,
            MeterType type,
            string? grouping = null,
            string? notes = null)
        {
            Id = id;
            Name = name;
            Signature = signature;
            Meter = meter;
            Type = type;
            Grouping = grouping;
            Notes = notes;
            CreatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Generates a descriptive name for a meter map based on its properties.
        /// </summary>
        public static string GenerateName(TimeSignature signature, MeterType type, string? grouping = null)
        {
            string baseName = $"{signature.BeatsPerMeasure}-{signature.BeatUnit}";

            return type switch
            {
                MeterType.Simple => $"{baseName}_Standard",
                MeterType.Compound => $"{baseName}_Compound",
                MeterType.Irregular when !string.IsNullOrEmpty(grouping) => $"{baseName}_{grouping.Replace("+", "plus")}",
                MeterType.Irregular => $"{baseName}_Irregular",
                _ => baseName
            };
        }

        /// <summary>
        /// Generates a unique ID for a meter map.
        /// </summary>
        public static string GenerateId(TimeSignature signature, MeterType type, string? grouping = null)
        {
            string name = GenerateName(signature, type, grouping);
            string timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            return $"{name}_{timestamp}";
        }
    }

    /// <summary>
    /// Classification of meter types.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum MeterType
    {
        Simple,      // 2/4, 4/4, 3/4 - binary subdivision
        Compound,    // 6/8, 9/8, 12/8 - ternary grouping
        Irregular,   // 5/4, 7/8 - asymmetric groupings
        Custom       // User-edited from any base type
    }
}
