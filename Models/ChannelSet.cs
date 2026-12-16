using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
 /// <summary>
 /// A named set of channels to display together in the channel set viewer.
 /// The viewer for each channel type decides its own rendering options.
 /// </summary>
 public sealed class ChannelSet
 {
 public const string DefaultSetName = "All Channels";

 public string Id { get; init; }
 public string Name { get; set; }
 public List<int> ChannelIndices { get; set; }
 public DateTimeOffset CreatedAt { get; init; }
 public DateTimeOffset UpdatedAt { get; set; }
 public bool IsSystemDefault { get; set; }

 public ChannelSet(string name, IEnumerable<int>? channelIndices = null)
 {
 Id = Guid.NewGuid().ToString("n");
 Name = string.IsNullOrWhiteSpace(name) ? "Untitled Set" : name.Trim();
 ChannelIndices = channelIndices != null ? new List<int>(channelIndices) : new List<int>();
 CreatedAt = DateTimeOffset.UtcNow;
 UpdatedAt = CreatedAt;
 }

 // Empty constructor for serializers
 public ChannelSet() : this("Untitled") { }

 public static ChannelSet CreateDefaultAllChannels(IEnumerable<int> channelIndices)
 {
 var set = new ChannelSet(DefaultSetName, channelIndices)
 {
 IsSystemDefault = true
 };
 return set;
 }

 public override string ToString()
 {
 return string.IsNullOrWhiteSpace(Name) ? base.ToString()! : Name;
 }
 }
}
