namespace Zylafaun.Models.Theory
{
 public static class NoteNaming
 {
 private static readonly string[] SharpNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
 private static readonly string[] FlatNames = { "C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B" };
 private static readonly int[] FlatMajorRoots = {5,10,3,8,1,6,11 }; // F,Bb,Eb,Ab,Db,Gb,Cb

 public static bool PreferFlats(MusicalKey key)
 {
 var mode = key.Mode;
 int majorRootPc;
 switch (mode)
 {
 case ModeName.Major:
 case ModeName.Ionian:
 case ModeName.Lydian:
 case ModeName.Mixolydian:
 case ModeName.Dorian:
 case ModeName.Phrygian:
 case ModeName.Locrian:
 case ModeName.MajorPentatonic:
 case ModeName.WholeTone:
 case ModeName.HalfStepWholeStep:
 case ModeName.WholeStepHalfStep:
 case ModeName.Chromatic:
 case ModeName.TwelveTone:
 default:
 majorRootPc = key.RootPitchClass; break;
 case ModeName.Minor:
 case ModeName.Aeolian:
 case ModeName.MinorPentatonic:
 case ModeName.HarmonicMinor:
 case ModeName.MelodicMinorAsc:
 majorRootPc = (key.RootPitchClass +3) %12; break; // relative major
 }
 foreach (var pc in FlatMajorRoots) if (pc == majorRootPc) return true;
 return false;
 }

 public static string ToName(int midi, bool preferFlats)
 {
 int pc = midi %12;
 int octave = (midi /12) -1;
 var name = preferFlats ? FlatNames[pc] : SharpNames[pc];
 return name + octave.ToString();
 }
 }
}
