namespace Zylafaun.Models.Theory
{
 // Describes a clef option. TranspositionSemitones applies only when mapping concert pitch to staff positions.
 public record ClefOption(ClefType Type, string Name, int TranspositionSemitones, bool IsPercussion, bool UsesDrumMap = false)
 {
 public string Display => Name;
 public override string ToString() => Display;
 }
}
