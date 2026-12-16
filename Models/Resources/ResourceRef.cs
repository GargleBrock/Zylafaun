namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Lightweight reference to an authoritative resource (identity + version semantics).
    /// </summary>
    public sealed class ResourceRef
    {
        public string Id { get; }
        public ResourceKind Kind { get; }
        public int? Version { get; }
        public bool FollowLatest { get; }
        public string? Label { get; }

        public ResourceRef(string id, ResourceKind kind, int? version = null, bool followLatest = true, string? label = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Resource id must be provided.", nameof(id));

            Id = id.Trim();
            Kind = kind;
            Version = version;
            FollowLatest = followLatest || version == null;
            Label = label;
        }

        public override string ToString()
        {
            var v = Version.HasValue ? $"@v{Version.Value}" : (FollowLatest ? "@latest" : "");
            return string.IsNullOrWhiteSpace(Label) ? $"{Kind}:{Id}{v}" : $"{Label} ({Kind}:{Id}{v})";
        }
    }
}