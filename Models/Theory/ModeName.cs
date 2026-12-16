namespace Zylafaun.Models.Theory
{
 // Primary index for the mode intervals matrix (case-sensitive names)
 public enum ModeName
 {
 // Diatonic (church) modes
 Ionian =0, // same interval pattern as Major
 Dorian =1,
 Phrygian =2,
 Lydian =3,
 Mixolydian =4,
 Aeolian =5, // same interval pattern as natural Minor
 Locrian =6,

 // Aliases for compatibility
 Major =7, // maps to Ionian pattern
 Minor =8, // maps to Aeolian pattern (natural minor)

 // Pentatonics
 MajorPentatonic =9,
 MinorPentatonic =10,

 // Minor variants
 HarmonicMinor =11,
 MelodicMinorAsc =12, // ascending melodic minor

 // Symmetric/other scales
 WholeTone =13, // whole step scale
 HalfStepWholeStep =14, // octatonic H-W
 WholeStepHalfStep =15, // octatonic W-H
 Chromatic =16,
 TwelveTone =17
 }
}
