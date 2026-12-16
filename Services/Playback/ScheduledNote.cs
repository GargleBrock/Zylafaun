using System;

namespace Zylafaun.Services.Playback
{
    public readonly record struct ScheduledNote(
        int Channel,
        int Pitch,
        int Velocity,
        TimeSpan StartOffset,
        TimeSpan Duration);
}
