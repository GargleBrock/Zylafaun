using System;
using Zylafaun.Models.Time;

namespace Zylafaun.Models.Resources.Time
{
    /// <summary>
    /// Authoritative wrapper for a metrical profile resource.
    /// A profile can be meter-led, cycle-led, or derived from other organizing principles.
    /// </summary>
    public sealed class MetricalProfileResource
    {
        public MetricalProfile Profile { get; }

        public MetricalProfileResource(MetricalProfile profile)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }
    }
}
