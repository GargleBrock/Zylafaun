namespace Zylafaun.Models
{
 /// <summary>
 /// Timing/notation policy mode.
 /// Composition: Metric is authoritative; Chronon derived (enforced gradually).
 /// Performance: relaxed, allows non-notatable values (future).
 /// </summary>
 public enum TimingMode
 {
 Composition,
 Performance
 }
}
