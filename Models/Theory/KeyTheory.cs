using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Zylafaun.Models.Theory;

namespace Zylafaun.Models
{
 public static class KeyTheory
 {
 // Mode intervals matrix indexed by ModeName (case-sensitive names).
 // Row format: [0] = tone count, [1..N] = semitone steps between successive scale degrees.
 public static readonly int[][] ModeIntervals = new int[] []
 {
 //0 Ionian (Major)
 new [] {7,2,2,1,2,2,2,1},
 //1 Dorian
 new [] {7,2,1,2,2,2,1,2},
 //2 Phrygian
 new [] {7,1,2,2,2,1,2,2},
 //3 Lydian
 new [] {7,2,2,2,1,2,2,1},
 //4 Mixolydian
 new [] {7,2,2,1,2,2,1,2},
 //5 Aeolian (Natural Minor)
 new [] {7,2,1,2,2,1,2,2},
 //6 Locrian
 new [] {7,1,2,2,1,2,2,2},
 //7 Major (alias of Ionian)
 new [] {7,2,2,1,2,2,2,1},
 //8 Minor (alias of Aeolian)
 new [] {7,2,1,2,2,1,2,2},
 //9 Major Pentatonic (5 tones)
 new [] {5,2,2,3,2,3},
 //10 Minor Pentatonic (5 tones)
 new [] {5,3,2,2,3,2},
 //11 Harmonic Minor
 new [] {7,2,1,2,2,1,3,1},
 //12 Melodic Minor (ascending)
 new [] {7,2,1,2,2,2,2,1},
 //13 WholeTone (6 tones of whole steps)
 new [] {6,2,2,2,2,2,2},
 //14 HalfStepWholeStep (octatonic H-W)
 new [] {8,1,2,1,2,1,2,1,2},
 //15 WholeStepHalfStep (octatonic W-H)
 new [] {8,2,1,2,1,2,1,2,1},
 //16 Chromatic (12 tones, all semitones)
 new [] {12,1,1,1,1,1,1,1,1,1,1,1,1},
 //17 TwelveTone (alias for chromatic, kept distinct for generative semantics later)
 new [] {12,1,1,1,1,1,1,1,1,1,1,1,1}
 };

 public static int GetToneCount(ModeName mode) => ModeIntervals[(int)mode][0];
 public static ReadOnlySpan<int> GetSteps(ModeName mode)
 {
 var row = ModeIntervals[(int)mode];
 return new ReadOnlySpan<int>(row,1, row.Length -1);
 }
 }

 public sealed class MusicalKey
 {
 public string Name { get; }
 public int ModeIndex { get; }
 public ZyNote[] Degrees { get; }
 public int RootPitchClass { get; }
 public ModeName Mode => (ModeName)ModeIndex;
 public MusicalKey(string name, int modeIndex, int rootPitchClass, ZyNote[] degrees)
 {
 Name = name; ModeIndex = modeIndex; RootPitchClass = rootPitchClass; Degrees = degrees;
 }
 }

 public sealed class KeyCatalog
 {
 private readonly Dictionary<string, int> _nameToIndex = new(StringComparer.Ordinal);
 private readonly List<MusicalKey> _keys = new();
 private readonly string _userFilePath;

 public KeyCatalog(string? userFilePath = null)
 {
 _userFilePath = userFilePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Zylafaun", "keys.json");
 Load();
 }

 public bool TryGetByName(string name, out MusicalKey key)
 {
 if (_nameToIndex.TryGetValue(NormalizeName(name), out var idx))
 {
 key = _keys[idx];
 return true;
 }
 key = null!; return false;
 }

 public MusicalKey GetOrCreate(string name)
 {
 if (TryGetByName(name, out var k)) return k;
 var generated = GenerateFromName(name);
 AddOrReplace(generated);
 Save();
 return generated;
 }

 private void AddOrReplace(MusicalKey key)
 {
 var norm = NormalizeName(key.Name);
 if (_nameToIndex.TryGetValue(norm, out var idx))
 {
 _keys[idx] = key;
 }
 else
 {
 _nameToIndex[norm] = _keys.Count;
 _keys.Add(key);
 }
 }

 private static string NormalizeName(string name) => name.Trim();

 private static (int RootPc, ModeName Mode) ParseKeyName(string name)
 {
 // Expected patterns: "A Major", "Bb Minor", "D Aeolian". Accidentals are ASCII: '#', 'b', '*'(double sharp), '%'(double flat).
 var parts = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
 if (parts.Length <2) throw new ArgumentException($"Invalid key name '{name}'");
 int rootPc = ParsePitchClass(parts[0]);
 ModeName mode = ParseMode(parts[1]);
 return (rootPc, mode);
 }

 private static int ParsePitchClass(string token)
 {
 // Case-sensitive: require 'A'..'G' as first char
 if (string.IsNullOrEmpty(token)) throw new ArgumentException("Empty root token");
 char letter = token[0];
 int basePc = letter switch
 {
 'C' =>0,
 'D' =>2,
 'E' =>4,
 'F' =>5,
 'G' =>7,
 'A' =>9,
 'B' =>11,
 _ => throw new ArgumentException($"Invalid root letter '{letter}' (must be A..G)")
 };
 // Process ASCII accidentals only: '#'=>+1, 'b'=>-1, '*'=>+2 (double sharp), '%'=>-2 (double flat)
 for (int i =1; i < token.Length; i++)
 {
 char acc = token[i];
 basePc = acc switch
 {
 '#' => (basePc +1) %12,
 'b' => (basePc +11) %12,
 '*' => (basePc +2) %12, // double sharp
 '%' => (basePc +10) %12, // double flat (-2)
 _ => throw new ArgumentException($"Invalid accidental '{acc}'. Use #, b, * (double sharp), % (double flat).")
 };
 }
 return basePc;
 }

 private static ModeName ParseMode(string token)
 {
 // Case-sensitive names only
 if (Enum.TryParse<ModeName>(token, ignoreCase: false, out var m)) return m;
 throw new ArgumentException($"Unknown mode '{token}'. Names are case-sensitive.");
 }

 private static MusicalKey GenerateFromName(string name)
 {
 var (rootPc, mode) = ParseKeyName(name);
 var steps = KeyTheory.GetSteps(mode);
 int tones = KeyTheory.GetToneCount(mode);
 var degrees = new ZyNote[tones];
 int currentPc = rootPc;
 int baseOct =5;
 int pitch =12 * baseOct + currentPc -12;
 degrees[0] = new ZyNote { MidiNoteNum = pitch };
 for (int i =1; i < tones; i++)
 {
 currentPc = (currentPc + steps[i -1]) %12;
 pitch =12 * baseOct + currentPc -12;
 degrees[i] = new ZyNote { MidiNoteNum = pitch };
 }
 return new MusicalKey(name, (int)mode, rootPc, degrees);
 }

 #region Persistence
 private sealed class KeyStoreModel
 {
 public int Version { get; set; } =1;
 public List<KeyModel> Keys { get; set; } = new();
 }
 private sealed class KeyModel
 {
 public string Name { get; set; } = "";
 public int ModeIndex { get; set; }
 public int RootPitchClass { get; set; }
 public int[] Degrees { get; set; } = Array.Empty<int>();
 }

 private void Load()
 {
 try
 {
 if (!File.Exists(_userFilePath)) return;
 var json = File.ReadAllText(_userFilePath);
 var model = JsonSerializer.Deserialize<KeyStoreModel>(json);
 if (model == null) return;
 _nameToIndex.Clear();
 _keys.Clear();
 foreach (var k in model.Keys)
 {
 var degrees = k.Degrees.Select(p => new ZyNote { MidiNoteNum = p }).ToArray();
 AddOrReplace(new MusicalKey(k.Name, k.ModeIndex, k.RootPitchClass, degrees));
 }
 }
 catch
 {
 // ignore malformed user file
 }
 }

 private void Save()
 {
 try
 {
 var dir = Path.GetDirectoryName(_userFilePath)!;
 if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
 var model = new KeyStoreModel
 {
 Keys = _keys.Select(k => new KeyModel
 {
 Name = k.Name,
 ModeIndex = k.ModeIndex,
 RootPitchClass = k.RootPitchClass,
 Degrees = k.Degrees.Select(n => n.MidiNoteNum).ToArray()
 }).ToList()
 };
 var json = JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true });
 var tmp = _userFilePath + ".tmp";
 File.WriteAllText(tmp, json);
 if (File.Exists(_userFilePath)) File.Delete(_userFilePath);
 File.Move(tmp, _userFilePath);
 }
 catch
 {
 // ignore IO errors for now
 }
 }
 #endregion
 }
}
