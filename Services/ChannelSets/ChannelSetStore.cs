using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Models
{
 /// <summary>
 /// Legacy channel set persistence helper.
 /// Still capable of loading user-defined sets from AppData so they can be imported into a composition.
 /// </summary>
 public sealed class ChannelSetStore
 {
 private readonly string _folder;
 private readonly string _filePath;

 private readonly JsonSerializerOptions _jsonOptions = new()
 {
 WriteIndented = true,
 DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
 };

 public ChannelSetStore(string? folder = null)
 {
 _folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun", "ChannelSets");
 Directory.CreateDirectory(_folder);
 _filePath = Path.Combine(_folder, "channelsets.json");
 }

 private IReadOnlyList<ChannelSet> LoadAll()
 {
 if (!File.Exists(_filePath)) return Array.Empty<ChannelSet>();
 try
 {
 using var fs = File.OpenRead(_filePath);
 var sets = JsonSerializer.Deserialize<List<ChannelSet>>(fs, _jsonOptions) ?? new List<ChannelSet>();
 return sets;
 }
 catch
 {
 return Array.Empty<ChannelSet>();
 }
 }

 public int ImportIntoComposition(Composition composition)
 {
 if (composition == null) throw new ArgumentNullException(nameof(composition));

 var legacySets = LoadAll();
 if (legacySets.Count == 0) return 0;

 int imported = 0;
 foreach (var legacy in legacySets)
 {
 if (legacy == null) continue;
 if (legacy.IsSystemDefault) continue;

 bool alreadyExists = composition.ChannelSets.Any(cs => string.Equals(cs.Name, legacy.Name, StringComparison.OrdinalIgnoreCase));
 if (alreadyExists) continue;

 var filtered = legacy.ChannelIndices
 ?.Where(idx => composition.GetChannelMetadata(idx) != null)
 .Distinct()
 .OrderBy(idx => idx)
 .ToList() ?? new List<int>();

 legacy.ChannelIndices = filtered;
 legacy.IsSystemDefault = false;
 composition.ChannelSets.Add(legacy);
 imported++;
 }

 if (imported > 0)
 {
 composition.TouchChannelSets();
 }

 return imported;
 }
 }
}
