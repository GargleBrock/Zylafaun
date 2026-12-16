using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources;

namespace Zylafaun.Tests
{
    public class PrecedenceSelectionTests
    {
        private readonly ITestOutputHelper _output;
        public PrecedenceSelectionTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void SelectsWinnersPerCategory()
        {
            var store = new SurfaceSpanStore();
            var registry = new ResourceRegistry();
            var resolver = new SpanResolutionService(registry);
            var selector = new PrecedenceSelectionService(store, resolver);

            // Resources
            registry.Register(ResourceKind.Role, "R1", 1, new { Name = "Role1" });
            registry.Register(ResourceKind.Progression, "P1", 1, new { Name = "Prog1" });

            int ch = 0;
            var length = new Span(0, 1000);

            var roleRef = new ResourceRef("R1", ResourceKind.Role);
            var progRef = new ResourceRef("P1", ResourceKind.Progression, 1, false);

            var roleDesc = new SurfaceSpanDescriptor("role", ch, new Span(0, 500), new[] { roleRef }, null, PrecedencePolicy.LocalRoleOrMotif);
            var progDesc = new SurfaceSpanDescriptor("prog", ch, new Span(0, 1000), new[] { progRef }, null, PrecedencePolicy.Structural);

            store.Upsert(roleDesc);
            store.Upsert(progDesc);

            var winners = selector.SelectWinningDescriptors(ch, length);
            _output.WriteLine($"Winners count: {winners.Length}");
            foreach (var w in winners) _output.WriteLine(w.ToString());

            Assert.Equal(2, winners.Length);
            Assert.Contains(winners, d => d.Precedence == PrecedencePolicy.Structural);
            Assert.Contains(winners, d => d.Precedence == PrecedencePolicy.LocalRoleOrMotif);
        }

        [Fact]
        public void SpecificityTiePrefersShorterSpan()
        {
            var store = new SurfaceSpanStore();
            var registry = new ResourceRegistry();
            var resolver = new SpanResolutionService(registry);
            var selector = new PrecedenceSelectionService(store, resolver);

            registry.Register(ResourceKind.Role, "R1", 1, new { Name = "Role1" });

            int ch = 0;
            var length = new Span(0, 1000);

            var roleRef = new ResourceRef("R1", ResourceKind.Role);

            var broad = new SurfaceSpanDescriptor("broad", ch, new Span(0, 800), new[] { roleRef }, null, PrecedencePolicy.LocalRoleOrMotif);
            var narrow = new SurfaceSpanDescriptor("narrow", ch, new Span(200, 600), new[] { roleRef }, null, PrecedencePolicy.LocalRoleOrMotif);

            store.Upsert(broad);
            store.Upsert(narrow);

            var winners = selector.SelectWinningDescriptors(ch, length);
            _output.WriteLine($"Winner: {winners[0].Id}");

            Assert.Single(winners);
            Assert.Equal("narrow", winners[0].Id);
        }

        [Fact]
        public void ResolvesPinnedVsLatestVersion()
        {
            var store = new SurfaceSpanStore();
            var registry = new ResourceRegistry();
            var resolver = new SpanResolutionService(registry);

            registry.Register(ResourceKind.Motif, "M1", 1, new { Name = "v1" });
            registry.Register(ResourceKind.Motif, "M1", 2, new { Name = "v2" });

            var pinned = new ResourceRef("M1", ResourceKind.Motif, version: 1, followLatest: false);
            var latest = new ResourceRef("M1", ResourceKind.Motif, version: null, followLatest: true);

            var descPinned = new SurfaceSpanDescriptor("pinned", 0, new Span(0, 100), new[] { pinned }, null);
            var descLatest = new SurfaceSpanDescriptor("latest", 0, new Span(0, 100), new[] { latest }, null);

            var selector = new PrecedenceSelectionService(store, resolver);
            store.Upsert(descPinned);
            store.Upsert(descLatest);

            var resolvedPinned = resolver.ResolveResources(descPinned);
            var resolvedLatest = resolver.ResolveResources(descLatest);

            _output.WriteLine($"Pinned version: {resolvedPinned[0].VersionUsed}");
            _output.WriteLine($"Latest version: {resolvedLatest[0].VersionUsed}");

            Assert.Single(resolvedPinned);
            Assert.Single(resolvedLatest);
            Assert.Equal(1, resolvedPinned[0].VersionUsed);
            Assert.Equal(2, resolvedLatest[0].VersionUsed);
        }
    }
}
