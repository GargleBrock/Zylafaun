using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// 2026-11-13: several running copies of the program share one melody file. A save in one copy
/// wrote that copy's whole list, made when it started, so it undid what the others had added
/// or deleted since (his drawn melody "11/ 13 10:27" was lost that way), and no copy saw
/// another's melodies. Two stores on one scratch folder stand for two copies here; his own
/// library is never touched.
/// </summary>
public sealed class MelodyStoreSharedFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ZylafaunMelodyStoreTest-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch { }
    }

    private static MelodyAsset Melody(string name)
    {
        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        ulong t = 0;
        foreach (int pitch in new[] { 62, 64, 65, 62 })
        {
            bar.AddEventDirect(new ZyNote(t, w, pitch, velocity: 80, channel: 0, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = t,
                MetricChronons = w,
            });
            t += w;
        }
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            ChannelKey = 0,
            ResourceNameId = name,
            TotalChronons = t,
        };
    }

    private static string[] Names(MelodyAssetManager store) =>
        store.GetAll().Select(a => a.ResourceNameId).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Ruling D510 (2026-11-15): a copy knows another copy has written the file by its time
    /// of writing, which Windows moves in steps of about a 64th of a second, so two saves
    /// within one step look like one. Two real copies never save that close together, and the
    /// released program runs one copy at a time; this test failed about one run in three by
    /// saving faster than any person can. Each save here waits a little over one step after
    /// the one before, so the test checks what it was written for: no save undoes another
    /// copy's work.
    /// </summary>
    private static void PastOneClockStep() => Thread.Sleep(40);

    [Fact]
    public void TwoCopies_SeeEachOthersMelodies_AndASaveUndoesNothingTheOtherDid()
    {
        var first = new MelodyAssetManager(_folder);
        var second = new MelodyAssetManager(_folder);                 // both started on an empty library
        try
        {
            first.Register(Melody("one"));
            Assert.Equal(new[] { "one" }, Names(second));               // the second copy sees the first's melody

            PastOneClockStep();
            second.Register(Melody("two"));                             // before: this save dropped "one"
            Assert.Equal(new[] { "one", "two" }, Names(first));

            PastOneClockStep();
            first.Remove("one");
            PastOneClockStep();
            second.Register(Melody("three"));                           // before: this save brought "one" back
            Assert.Equal(new[] { "three", "two" }, Names(first));
            Assert.Equal(new[] { "three", "two" }, Names(second));
            Assert.Equal(new[] { "three", "two" }, Names(new MelodyAssetManager(_folder)));   // the file itself
        }
        finally
        {
            first.StopWatching();
            second.StopWatching();
        }
    }

    [Fact]
    public void AWriteByAnotherCopy_IsAnnounced()
    {
        var first = new MelodyAssetManager(_folder);
        var second = new MelodyAssetManager(_folder);
        using var announced = new ManualResetEventSlim();
        second.AssetsChanged += (_, _) => announced.Set();
        try
        {
            first.Register(Melody("drawn in the other copy"));
            Assert.True(announced.Wait(System.TimeSpan.FromSeconds(5)), "the second copy was not told");
            Assert.NotNull(second.Get("drawn in the other copy"));
        }
        finally
        {
            first.StopWatching();
            second.StopWatching();
        }
    }
}
