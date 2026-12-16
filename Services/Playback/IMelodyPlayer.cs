using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Zylafaun.Services.Playback
{
    public interface IMelodyPlayer : IDisposable
    {
        Task PlayPitchSequenceAsync(
            IReadOnlyList<int> midiPitches,
            TimeSpan noteDuration,
            int channel,
            int velocity,
            CancellationToken cancellationToken);

        void Stop();
    }
}
