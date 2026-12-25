using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// One MIDI message as the two Aftertouch message lists show it: a voice's, in the Channel
    /// Properties window, and a MIDI number's, in the Audio/MIDI window (D281 tenth and
    /// fifteenth amendments).
    /// </summary>
    internal sealed record AftertouchMessageEntry(AftertouchMessage Message, string Name)
    {
        /// <summary>The messages, in the order the lists show them.</summary>
        public static readonly IReadOnlyList<AftertouchMessageEntry> All = new AftertouchMessageEntry[]
        {
            new(AftertouchMessage.KeyPressure, "Key pressure"),
            new(AftertouchMessage.ModWheel, "Mod wheel"),
            new(AftertouchMessage.Expression, "Expression")
        };

        /// <summary>The entry of <paramref name="message"/>.</summary>
        public static AftertouchMessageEntry Of(AftertouchMessage message)
        {
            foreach (var entry in All)
                if (entry.Message == message) return entry;
            return All[0];
        }

        public override string ToString() => Name;
    }
}
