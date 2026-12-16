namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The name a person reads for each <see cref="AttributeType"/> member — in the
    /// attribute editor's Type drop list (D394 second amendment, 2026-10-23) and
    /// wherever else a type is shown. The identifiers cannot carry a space or an
    /// accent; the display names do. Files never use these: a type is written to a
    /// file by its member NAME.
    /// </summary>
    public static class AttributeTypeNames
    {
        /// <summary>The display name of a type.</summary>
        public static string DisplayName(AttributeType type) => type switch
        {
            AttributeType.CounterpointAgents => "Counterpoint Agents",
            AttributeType.RhythmicCells => "Rhythmic Cells",
            AttributeType.IdeeFixe => "Idée Fixe",
            AttributeType.Midi => "MIDI",
            _ => type.ToString(),
        };
    }
}
