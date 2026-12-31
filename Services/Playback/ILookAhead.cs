namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// A destination that sounds every note a fixed time after it is sent, in order to know what
    /// follows it: SynfulOrchestra (ruling D612). Its time is counted in frames of its own sound,
    /// not by the clock, so a stretch of it can be worked through faster than it lasts.
    /// </summary>
    internal interface ILookAhead
    {
        /// <summary>The frames of sound it makes for one second.</summary>
        int FramesPerSecond { get; }

        /// <summary>How long after it is sent a note sounds, in frames.</summary>
        int LookAheadFrames { get; }

        /// <summary>Makes the next <paramref name="frames"/> frames of its sound at once and throws
        /// them away. Notes sent before the call begin with them.</summary>
        void WorkThrough(int frames);

        /// <summary>The look ahead is worked through: what it makes from here on is heard.</summary>
        void EndLookAhead();
    }
}
