using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The key a chord readout reads (D399 sixth amendment, 2026-12-12). Until then the chord at
    /// the cursor and the keypad's chord names read a key from the master channel alone, where
    /// only the keypad's whole-piece Key marker wrote one; that marker is gone, and the dialogs
    /// write keys on the staves.
    /// </summary>
    public static class KeyInForce
    {
        /// <summary>The key-signature marker in force on a channel: its own, else the master channel's.</summary>
        public static ZyKeySignature? MarkerOn(Composition? composition, int channel, ulong at)
            => composition == null ? null : composition.ChannelKeySignatureAt(channel, at) ?? composition.RootKeySignatureAt(at);

        /// <summary>The key in force on a channel; null where none is, and under the atonal marker.</summary>
        public static KeySignature? On(Composition? composition, int channel, ulong at)
            => MarkerOn(composition, channel, at)?.Key;

        /// <summary>
        /// The one key every pitched staff stands in at the instant. Where the staves stand in
        /// different keys, or some in none, the master channel's key if the piece has one, else
        /// null: notes of several staves are then read with no key.
        /// </summary>
        public static KeySignature? OfAllStaves(Composition? composition, ulong at)
        {
            if (composition == null) return null;
            var keys = ModalStaves.PitchedStaves(composition).Select(ch => On(composition, ch, at)).Distinct().ToList();
            return keys.Count == 1 ? keys[0] : composition.RootKeySignatureAt(at)?.Key;
        }
    }
}
