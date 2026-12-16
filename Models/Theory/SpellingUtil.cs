namespace Zylafaun.Models.Theory
{
 /// <summary>
 /// Helper for packing/unpacking spelling flags in NotePayload.
 /// Bit0 = Manual override requested by user.
 /// </summary>
 public static class SpellingUtil
 {
 public const byte ManualBit =0x01;

 public static bool IsManual(byte flags) => (flags & ManualBit) !=0;

 public static byte SetManual(byte flags, bool manual) => manual ? (byte)(flags | ManualBit) : (byte)(flags & ~ManualBit);
 }
}
