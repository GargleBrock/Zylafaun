namespace Zylafaun.Models
{
 /// <summary>
 /// Flags for durations. Orthogonal to the metric value; used for rendering and playback merge.
 /// Bits 0-1: tie state (combinable). Bits 2-3: tuplet position (2-bit packed enum, mask 0xC).
 /// </summary>
 [System.Flags]
 public enum TieFlags
 {
 None =0,
 Left =1,
 Right =2,
 Both = Left | Right,

 // Tuplet position (2-bit packed enum in bits 2-3; extract with & TupletMask)
 TupletMask =0xC,
 TupletNone =0x0,
 TupletStart =0x4,
 TupletInner =0x8,
 TupletEnd =0xC
 }
}
