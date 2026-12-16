using System.Collections.Generic;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Search Replay, stage 4: everything the piano roll needs to replay one
    /// audited search — built by the studio's Audit right after a successful
    /// joint-voice-search deployment, handed to the piano roll alongside the piece.
    /// Lives in memory only; replaced by the next Audit.
    /// </summary>
    /// <param name="Model">The scrubbable replay over the recorded trace.</param>
    /// <param name="FixedChannels">Channels of the given voices (cantus firmus,
    /// drone) — drawn at full strength as the search's given material.</param>
    /// <param name="FreeSlotToChannel">Engine free-slot index → the channel its
    /// solved voice was assembled into (colors the provisional notes).</param>
    /// <param name="SeamBacktrackingLimit">The deployed agent's limit (C9-10),
    /// anchoring the floor line.</param>
    /// <param name="EventsTruncated">True when the recorder's event cap dropped
    /// events (the replay then shows a truncated search).</param>
    /// <param name="RefusalDetailTruncated">True when per-pitch refusal detail
    /// was dropped past the detail cap.</param>
    /// <param name="AgentName">For the transport strip's title.</param>
    /// <param name="Seed">For the transport strip's title.</param>
    public sealed record SearchReplayHandoff(
        SearchReplayModel Model,
        IReadOnlyList<int> FixedChannels,
        IReadOnlyDictionary<int, int> FreeSlotToChannel,
        int SeamBacktrackingLimit,
        bool EventsTruncated,
        bool RefusalDetailTruncated,
        string AgentName,
        long Seed);
}
