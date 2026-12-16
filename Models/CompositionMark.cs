namespace Zylafaun.Models
{
 /// <summary>
 /// A user mark placed on the time axis (absolute ticks from start).
 /// </summary>
 public class CompositionMark
 {
 public long AbsoluteTicks { get; set; }
 public string? Label { get; set; }

 public CompositionMark() { }
 public CompositionMark(long absoluteTicks, string? label = null)
 {
 AbsoluteTicks = absoluteTicks;
 Label = label;
 }

 public override string ToString() => Label is null ? AbsoluteTicks.ToString() : $"{Label} @ {AbsoluteTicks}";
 }
}
