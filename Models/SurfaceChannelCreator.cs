using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// Abstraction responsible for ensuring appropriate surface channels exist.
    /// Called by CompositionRoot when composition has 0 channels (user left it to the system to decide).
    /// Creates a sensible default set of channels based on composition requirements.
    /// </summary>
    public sealed class SurfaceChannelCreator : Abstraction
    {
        private static readonly string[] DefaultChannelNames = new[] { "Soprano", "Bass" };

        public SurfaceChannelCreator(string id, string treeId)
            : base(id, dimension: "structural", treeId: treeId)
        {
        }

        public override bool CanActivate(IBlackboard board, Span span) => !span.IsEmpty;

        public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason)
        {
            reason = null;
            return true;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            if (span.IsEmpty)
                return BuildResult.Fail("Empty span");

            var composition = (board as InMemoryBlackboard)?.Composition;
            if (composition == null)
            {
                var placeholder = ResourceOf(
                    "SurfaceChannels",
                    span,
                    new { Count = 0, Note = "Composition not bound; skipping channel creation" },
                    Provenance.Generated(Id));
                return BuildResult.Ok(placeholder);
            }

            var surfaceChannels = composition.GetSurfaceChannelsByScoreOrder().ToList();
            var createdChannels = new List<ChannelMetadata>();

            if (surfaceChannels.Count == 0)
            {
                foreach (var (name, order) in DefaultChannelNames.Select((n, index) => (n, index)))
                {
                    var channelIndex = composition.CreateSurfaceChannel(name, order);
                    var metadata = composition.GetChannelMetadata(channelIndex);
                    if (metadata != null)
                    {
                        surfaceChannels.Add(metadata);
                        createdChannels.Add(metadata);
                    }
                }
            }

            var payload = new
            {
                Count = surfaceChannels.Count,
                Created = createdChannels.Count,
                Channels = surfaceChannels.Select(c => new
                {
                    c.ChannelIndex,
                    c.Name,
                    c.ScoreOrder,
                    c.HierarchyLevel
                }).ToArray()
            };

            var resource = ResourceOf("SurfaceChannels", span, payload, Provenance.Generated(Id));
            return BuildResult.Ok(resource);
        }
    }
}
