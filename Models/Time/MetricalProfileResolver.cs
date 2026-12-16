using System;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Time;

namespace Zylafaun.Models.Time
{
    public static class MetricalProfileResolver
    {
        public static MetricalProfile ResolveOrNeutral(ChannelSchematic schematic)
        {
            if (schematic == null) throw new ArgumentNullException(nameof(schematic));

            // Prefer an explicit metrical profile among local intents.
            foreach (var rr in schematic.LocalIntents)
            {
                if (rr.Kind != ResourceKind.MetricalProfile) continue;

                if (rr.Payload is MetricalProfileResource mpr)
                    return mpr.Profile;

                if (rr.Payload is MetricalProfile mp)
                    return mp;
            }

            return MetricalProfile.Neutral;
        }
    }
}
