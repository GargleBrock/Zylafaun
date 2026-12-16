using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Services;

namespace Zylafaun.Services.Playback
{
    public sealed class SoundfontMelodyPlayer : IMelodyPlayer
    {
        private readonly SoundfontPlayer _soundfontPlayer;
        private readonly ScheduledPlaybackService _scheduled;

        public SoundfontMelodyPlayer(SoundfontPlayer soundfontPlayer)
        {
            _soundfontPlayer = soundfontPlayer ?? throw new ArgumentNullException(nameof(soundfontPlayer));
            _scheduled = new ScheduledPlaybackService(_soundfontPlayer);
        }

        public Task PlayPitchSequenceAsync(
            IReadOnlyList<int> midiPitches,
            TimeSpan noteDuration,
            int channel,
            int velocity,
            CancellationToken cancellationToken)
        {
            return _scheduled.PlayPitchSequenceAsync(midiPitches, noteDuration, channel, velocity, cancellationToken);
        }

        public void Stop()
        {
            _soundfontPlayer.Stop();
        }

        public void Dispose()
        {
            // SoundfontPlayer lifetime is owned by higher-level engine.
        }
    }
}
