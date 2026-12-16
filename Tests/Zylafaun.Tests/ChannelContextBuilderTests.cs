using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources;

namespace Zylafaun.Tests
{
    public class ChannelSchematicBuilderTests
    {
        [Fact]
        public void BuildsChannelSchematicWithSingleSourcesAndLocals()
        {
            var store = new SurfaceSpanStore();
            var registry = new ResourceRegistry();
            var resolver = new SpanResolutionService(registry);
            var selector = new PrecedenceSelectionService(store, resolver);
            var builder = new ChannelSchematicBuilder(store, resolver, selector);

            // Authoritative resources
            registry.Register(ResourceKind.Progression, "P1", 1, new { Name = "Prog1" });
            registry.Register(ResourceKind.Role, "R1", 1, new { Name = "Role1" });
            registry.Register(ResourceKind.Motif, "M1", 1, new { Name = "Motif1" });

            int ch = 0;
            var seg = new Span(0, 1000);

            // Spans
            var progRef = new ResourceRef("P1", ResourceKind.Progression, 1, false);
            var roleRef = new ResourceRef("R1", ResourceKind.Role, 1, false);
            var motifRef = new ResourceRef("M1", ResourceKind.Motif, 1, false);

            store.Upsert(new SurfaceSpanDescriptor("prog", ch, seg, new[] { progRef }, null, PrecedencePolicy.Structural));
            store.Upsert(new SurfaceSpanDescriptor("role", ch, new Span(0, 600), new[] { roleRef }, null, PrecedencePolicy.LocalRoleOrMotif));
            store.Upsert(new SurfaceSpanDescriptor("motif", ch, new Span(200, 400), new[] { motifRef }, null, PrecedencePolicy.LocalRoleOrMotif));

            // Quick check: structural resolves
            var structuralDesc = new SurfaceSpanDescriptor("struct-check", ch, seg, new[] { progRef }, null, PrecedencePolicy.Structural);
            var structuralResolved = resolver.ResolveResources(structuralDesc);
            Assert.True(structuralResolved.Count > 0, "Structural progression did not resolve");

            var ctx = builder.Build(ch, seg);

            Assert.NotNull(ctx.Structural);
            Assert.NotNull(ctx.Role);
            Assert.Single(ctx.LocalIntents);
            Assert.Equal(ResourceKind.Motif, ctx.LocalIntents[0].Kind);
            Assert.Equal(ch, ctx.ChannelIndex);
            Assert.Equal(seg, ctx.Segment);
        }
    }
}
