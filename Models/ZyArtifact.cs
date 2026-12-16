using System.Runtime.CompilerServices;

namespace Zylafaun.Models
{
 /// <summary>
 /// Represents an Artifact – undefined time space in a measure.
 /// This is a system-generated non-note/non-rest segment that appears when a measure has
 /// undefined duration after all notes and rests are accounted for.
 /// </summary>
 public class ZyArtifact : ChannelEvent, ICloneable
 {
 #region Public Properties

 /// <summary>
 /// Gets the type of this channel event.
 /// Note: Uses Rest for compatibility with existing pipelines that only distinguish Note/Rest.
 /// </summary>
 public override ChannelEventMidi EventType => ChannelEventMidi.Rest;

 /// <summary>An artifact carries no event number (D448 third amendment).</summary>
 public override bool TakesEventId => false;

 /// <summary>
 /// Gets a description of the artifact kind.
 /// </summary>
 public string ArtifactType => "Artifact";

 #endregion

 #region Constructors

 /// <summary>
 /// Creates a new artifact with default duration
 /// </summary>
 public ZyArtifact() : base()
 {
 MetricChronons =0;
 SourceKind = EventSourceKind.Artifact;
 }

 /// <summary>
 /// Creates a new artifact with specified parameters
 /// </summary>
 public ZyArtifact(long startTime, long duration, int channel =0)
 : base(startTime, channel, EventSourceKind.Artifact)
 {
 MetricChronons = (ulong?)Math.Max(1L, duration);
 }

 /// <summary>
 /// Creates a new artifact with specified parameters
 /// </summary>
 public ZyArtifact(ulong startTime, ulong duration, int channel =0)
 : base(startTime, channel, EventSourceKind.Artifact)
 {
 MetricChronons = (ulong?)Math.Max(1UL, duration);
 }

 #endregion

 #region Public Methods

 /// <summary>
 /// Resizes the artifact duration
 /// </summary>
 public void Resize(long newDuration)
 {
 MetricChronons = (ulong?)Math.Max(1L, newDuration);
 }

 /// <summary>
 /// Resizes the artifact duration
 /// </summary>
 public void Resize(ulong newDuration)
 {
 MetricChronons = (ulong?)Math.Max(1UL, newDuration);
 }

 /// <summary>
 /// Creates a deep copy of this artifact
 /// </summary>
 public object Clone()
 {
 return new ZyArtifact
 {
 StartTime = this.StartTime,
 MetricChronons = this.MetricChronons,
 AbsoluteStartTime = this.AbsoluteStartTime,
 MeasureNumber = this.MeasureNumber,
 Channel = this.Channel,
 IsSelected = false,
 IsMuted = this.IsMuted,
 SourceKind = EventSourceKind.Artifact, // Always artifact
 AlteredByUser = this.AlteredByUser, // D141: travels with the copy
 MetricLength = this.MetricLength
 };
 }

 #endregion

 #region Overrides

 public override string ToString()
 {
 var dur = MetricChronons ?? 0UL;
 var durTicks = dur > long.MaxValue ? long.MaxValue : (long)dur;
 var metricLength = MetricLength ?? MetricLength.FromTicks(durTicks, 480);
 return $"?? Artifact {metricLength.GetCompactDescription()} ({MetricChronons} chronons) @ m.{MeasureNumber}";
 }

 #endregion
 }
}
