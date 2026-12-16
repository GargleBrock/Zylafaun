using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.SlotArena;

namespace Zylafaun.Services.Generators
{
 /// <summary>
 /// Example generator that creates a simple melodic pattern.
 /// Demonstrates direct data structure writes without view updates.
 /// </summary>
 public class SimpleMelodyGenerator : ICompositionGenerator
 {
 public string GeneratorName => "Simple Melody Generator";

 public async Task<GenerationResult> GenerateAsync(
 Composition composition,
 GenerationContext context,
 IProgress<GenerationProgress>? progress = null,
 CancellationToken cancellationToken = default)
 {
 var totalStopwatch = Stopwatch.StartNew();
 var phaseStopwatch = Stopwatch.StartNew();
 int eventsGenerated =0;
 var channelsAffected = new HashSet<int>();

 // Optional: semantics store passed via context (not used for plain notes here)
 var semantics = context.Parameters != null &&
 context.Parameters.TryGetValue("SemanticsStore", out var ssObj) &&
 ssObj is SemanticsStore ss ? ss : null;

 string sep = new string('=',80);
 Debug.WriteLine("\n" + sep);
 Debug.WriteLine("SIMPLE MELODY GENERATOR - STARTING");
 Debug.WriteLine(sep);
 Debug.WriteLine($" Composition: {composition.Title}");
 Debug.WriteLine($" Measures: {context.StartMeasure} to {context.EndMeasure}");
 Debug.WriteLine($" Target Channels: {string.Join(", ", context.TargetChannels)}");

 try
 {
 if (context.TargetChannels == null || context.TargetChannels.Count ==0)
 {
 return new GenerationResult { Success = false, ErrorMessage = "No target channels specified" };
 }

 int totalMeasures = context.EndMeasure - context.StartMeasure +1;
 int processedMeasures =0;

 var random = new Random(context.Parameters != null && context.Parameters.TryGetValue("Seed", out var seedObj) && seedObj is int seedVal ? seedVal :42);
 int minPitch = context.Parameters != null && context.Parameters.TryGetValue("MinPitch", out var minObj) && minObj is int minVal ? minVal :60;
 int maxPitch = context.Parameters != null && context.Parameters.TryGetValue("MaxPitch", out var maxObj) && maxObj is int maxVal ? maxVal :72;
 int velocity = context.Parameters != null && context.Parameters.TryGetValue("Velocity", out var velObj) && velObj is int velVal ? velVal :80;

 Debug.WriteLine("\n[PHASE1: Initialize Parameters]");
 Debug.WriteLine($" MinPitch: {minPitch}, MaxPitch: {maxPitch}, Velocity: {velocity}");
 Debug.WriteLine($" Time: {phaseStopwatch.Elapsed.TotalMilliseconds:F2}ms");

 // Phase2: Generate events
 phaseStopwatch.Restart();
 Debug.WriteLine("\n[PHASE2: Generate Events]");

 // Slot/generation counters for node pool demo
 int nextSlot =0;
 int generationCounter =1;

 for (int measureNum = context.StartMeasure; measureNum <= context.EndMeasure; measureNum++)
 {
 if (cancellationToken.IsCancellationRequested)
 {
 return new GenerationResult
 {
 Success = false,
 ErrorMessage = "Generation cancelled by user",
 EventsGenerated = eventsGenerated,
 MeasuresAffected = processedMeasures,
 ChannelsAffected = channelsAffected.Count
 };
 }

 var measure = composition.GetMeasure(measureNum);
 if (measure == null) continue;

 ulong measureDuration = measure.Duration;

 foreach (int channelIndex in context.TargetChannels)
 {
 channelsAffected.Add(channelIndex);
 var channelBar = measure.GetChannelBar(channelIndex);
 if (channelBar is not ChannelBar_Voice voiceBar)
 continue;

 if ((context.Parameters == null || !context.Parameters.TryGetValue("ClearExisting", out var clearObj)) || (clearObj as bool?) == true)
 {
 voiceBar.ClearEvents();
 }

 ulong currentTime = 0;
 ulong quarterChronons = ChrononTime.GetNoteLength(4, 0, 1, 1);
 ulong[] noteDurationsChronons = { quarterChronons, quarterChronons / 2, quarterChronons * 2 };

 while (currentTime < measureDuration)
 {
 ulong remainingTime = measureDuration - currentTime;
 ulong noteDuration = noteDurationsChronons[random.Next(noteDurationsChronons.Length)];
 if (noteDuration == 0) noteDuration = 1;
 if (noteDuration > remainingTime) noteDuration = remainingTime;

 int pitch = random.Next(minPitch, maxPitch + 1);
 var note = new ZyNote
 {
 StartTime = currentTime,
 MetricChronons = noteDuration,
 MidiNoteNum = pitch,
 Velocity = velocity,
 Channel = channelIndex,
 MeasureNumber = measureNum,
 AbsoluteStartTime = measure.StartTime + currentTime,
 SourceKind = EventSourceKind.Generated,
 MetricLength = ChrononTime.ToMetricLength(noteDuration)
 };

 voiceBar.AddEvent(note, composition);
 eventsGenerated++;

 // Create node (chronon fields mapped directly from ticks for now)
 var node = NodeFactory.CreateFromNote(note, nextSlot, generationCounter,
 note.StartTime > long.MaxValue ? long.MaxValue : (long)note.StartTime,
 (note.MetricChronons ?? 0UL) > long.MaxValue ? long.MaxValue : (long)(note.MetricChronons ?? 0UL),
 0, 0);
 _ = node;

 nextSlot++;
 if (nextSlot >= 32000)
 {
 nextSlot = 0;
 generationCounter++;
 }

 currentTime += noteDuration;
 if (eventsGenerated % 100 == 0 && cancellationToken.IsCancellationRequested)
 break;
 }
 }

 processedMeasures++;

 progress?.Report(new GenerationProgress
 {
 CurrentMeasure = measureNum,
 TotalMeasures = totalMeasures,
 EventsGenerated = eventsGenerated,
 StatusMessage = $"Generating measure {measureNum}/{context.EndMeasure}"
 });

 await Task.Yield();

 if (measureNum %10 ==0)
 {
 Debug.WriteLine($" Measure {measureNum}/{context.EndMeasure}: {eventsGenerated} events so far");
 }
 }

 var generationTime = phaseStopwatch.Elapsed;
 Debug.WriteLine($" Generation complete: {eventsGenerated} events in {generationTime.TotalMilliseconds:F2}ms");
 Debug.WriteLine($" Events/second: {eventsGenerated / Math.Max(0.001, generationTime.TotalSeconds):N0}");

 totalStopwatch.Stop();

 Debug.WriteLine("\n" + sep);
 Debug.WriteLine("SIMPLE MELODY GENERATOR - COMPLETE");
 Debug.WriteLine(sep);
 Debug.WriteLine($" Events Generated: {eventsGenerated:N0}");
 Debug.WriteLine($" Measures Affected: {processedMeasures}");
 Debug.WriteLine($" Channels Affected: {channelsAffected.Count}");
 Debug.WriteLine($" Total Time: {totalStopwatch.Elapsed.TotalMilliseconds:F2}ms");
 Debug.WriteLine($" Pure Generation Time: {generationTime.TotalMilliseconds:F2}ms");
 Debug.WriteLine($" Events/second: {eventsGenerated / Math.Max(0.001, totalStopwatch.Elapsed.TotalSeconds):N0}");
 Debug.WriteLine(sep + "\n");

 return new GenerationResult
 {
 Success = true,
 EventsGenerated = eventsGenerated,
 MeasuresAffected = processedMeasures,
 ChannelsAffected = channelsAffected.Count,
 Duration = totalStopwatch.Elapsed,
 AdditionalData = new Dictionary<string, object>
 {
 ["EventsPerSecond"] = eventsGenerated / Math.Max(0.001, totalStopwatch.Elapsed.TotalSeconds),
 ["PureGenerationTimeMs"] = generationTime.TotalMilliseconds
 }
 };
 }
 catch (Exception ex)
 {
 Debug.WriteLine("\n" + sep);
 Debug.WriteLine("SIMPLE MELODY GENERATOR - ERROR");
 Debug.WriteLine(sep);
 Debug.WriteLine($" Exception: {ex.Message}");
 Debug.WriteLine($" Stack Trace: {ex.StackTrace}");
 Debug.WriteLine(sep + "\n");

 return new GenerationResult
 {
 Success = false,
 ErrorMessage = $"Generation failed: {ex.Message}",
 EventsGenerated = eventsGenerated,
 MeasuresAffected = context.EndMeasure - context.StartMeasure +1,
 ChannelsAffected = channelsAffected.Count
 };
 }
 }
 }
}
