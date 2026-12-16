namespace Zylafaun.Models.Theory
{
 // Clef types supported by the score UI. These are visual/notation concepts.
 // Pitched objects (e.g., ZyNote) keep concert pitch; transposition is applied only in display mapping.
 public enum ClefType
 {
 TrebleG,
 TrebleG_OctaveUp, //8va (15ma for double up)
 TrebleG_DoubleOctaveUp,
 TrebleG_OctaveDown, //8vb (15mb for double down)
 TrebleG_DoubleOctaveDown,

 AltoC,
 TenorC,
 SopranoC,

 BaritoneF, // Baritone in F; kept separate from BassF for clarity
 BassF,

 Percussion,
 PercussionWithDrumMap, // Single explicit list entry with flag baked in

 // The bass clef an octave up and down (D408 second amendment: chant's F+8 and F-8).
 // Appended last so the numbers of the clefs above never change.
 BassF_OctaveUp,
 BassF_OctaveDown
 }
}
