using System;

namespace Zylafaun.Services.Playback
{
    /// <summary>Which content the position belongs to (the piano roll's two mutually exclusive modes).</summary>
    public enum PlaybackContentSource
    {
        Composition,
        AssetWorkspace
    }

    public sealed class PlaybackPositionEventArgs : EventArgs
    {
        public PlaybackPositionEventArgs(double positionChronons, bool isPlaying, PlaybackContentSource source)
        {
            PositionChronons = positionChronons;
            IsPlaying = isPlaying;
            Source = source;
        }

        /// <summary>Playback position in chronons from the start of the content.</summary>
        public double PositionChronons { get; }

        /// <summary>False exactly once per playback, on the stop notification.</summary>
        public bool IsPlaying { get; }

        public PlaybackContentSource Source { get; }
    }

    /// <summary>
    /// The app-wide playback position publisher (plan M2, OD2 resolution under D298).
    /// The view that owns playback pushes the frame-smoothed position in here once per
    /// displayed frame; any listener (the notation window's cursor first) subscribes here
    /// instead of reaching into the piano roll's private scheduler. A caller with no
    /// window can publish or listen — the D78 placement test.
    ///
    /// <para>Threading: publishers call from the UI thread (the per-frame visual update),
    /// and events are raised synchronously on the caller's thread. Subscribers that touch
    /// UI need no marshalling as long as that convention holds.</para>
    /// </summary>
    public sealed class PlaybackPositionFeed
    {
        public static PlaybackPositionFeed Instance { get; } = new();

        /// <summary>Raised on every position push and once, with IsPlaying=false, on stop.</summary>
        public event EventHandler<PlaybackPositionEventArgs>? PositionChanged;

        public bool IsPlaying { get; private set; }
        public double PositionChronons { get; private set; }
        public PlaybackContentSource Source { get; private set; }

        /// <summary>Publish the current position of a running playback.</summary>
        public void Publish(double positionChronons, PlaybackContentSource source)
        {
            IsPlaying = true;
            PositionChronons = positionChronons;
            Source = source;
            PositionChanged?.Invoke(this, new PlaybackPositionEventArgs(positionChronons, true, source));
        }

        /// <summary>Publish that playback ended (idempotent; only notifies while playing).</summary>
        public void PublishStopped()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            PositionChanged?.Invoke(this, new PlaybackPositionEventArgs(PositionChronons, false, Source));
        }
    }
}
