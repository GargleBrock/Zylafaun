using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests.Dynamics;

public class SemiologicalOffsetPipelineTests
{
    // The coordinator must stamp nonzero per-note offsets at emission time.
    [Fact]
    public void Coordinator_StampsNonZeroSemiologicalOffsets()
    {
        int totalNotes = 0, totalNonNull = 0, totalNonZero = 0;

        for (int seed = 0; seed < 20; seed++)
        {
            // A built unit on the projector's path (D375 removed the corpus fitting
            // this test once drove with γ = 1 on a bare unit).
            var root = new ChantSuiteNode();
            root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));

            var coordinator = new ChantGenerationCoordinator();
            var units = coordinator.GenerateMelodies(root, rng: new Random(seed));
            if (units.Count == 0) continue;

            var emissions = coordinator.ProcessAndEmitAll(
                units, RhythmApproach.PseudoMetric, $"diag-{seed}", new Random(unchecked(seed * 397)));

            var notes = emissions.SelectMany(e => e.Events).OfType<ZyNote>().ToList();
            totalNotes += notes.Count;
            totalNonNull += notes.Count(n => n.SemiologicalOffset.HasValue);
            totalNonZero += notes.Count(n => (n.SemiologicalOffset ?? 0) != 0);
        }

        Assert.True(totalNonNull > 0, "Post-pass stamped no offsets at all (join failed).");
        Assert.True(totalNonZero > 0, "Offsets stamped but all zero (centering wiped everything).");
    }

    // Regression: LoadMelodyAsset rebuilds the placed ZyNotes; it must carry the
    // SemiologicalOffset onto them or the velocity lane seeds a flat envelope.
    [Fact]
    public void LoadMelodyAsset_PreservesSemiologicalOffset()
    {
        RunOnStaThread(() =>
        {
            ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var bars = ImmutableArray.CreateBuilder<ChannelBar>();

            // Two bars, one note each, with distinct nonzero offsets.
            var bar0 = new ChannelBar_Voice(0, 1);
            bar0.AddEventDirect(new ZyNote(0, quarter, 60, 64, 0, EventSourceKind.Generated)
            {
                AbsoluteStartTime = 0,
                SemiologicalOffset = 11,
            });
            bars.Add(bar0);

            var bar1 = new ChannelBar_Voice(0, 2);
            bar1.AddEventDirect(new ZyNote(0, quarter, 62, 64, 0, EventSourceKind.Generated)
            {
                AbsoluteStartTime = whole,
                SemiologicalOffset = -7,
            });
            bars.Add(bar1);

            var asset = new MelodyAsset
            {
                Bars = bars.ToImmutable(),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "offset-roundtrip",
                TotalChronons = 2 * whole
            };

            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);

            var loaded = vm.AssetWorkspace!.GetAllNotes()
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

            Assert.Equal(2, loaded.Count);
            Assert.Equal(11, loaded[0].SemiologicalOffset);
            Assert.Equal(-7, loaded[1].SemiologicalOffset);
        });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? ex = null;
        var t = new Thread(() => { try { body(); } catch (Exception e) { ex = e; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (ex != null) throw ex;
    }
}
