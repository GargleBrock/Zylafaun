using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-283 (2026-12-31): the piano roll opened no more than 128 measures of an asset, and Save
    /// then stored no more than those. Each test keeps its library file in a folder of its own.
    /// </summary>
    public sealed class LongAssetSavedTests : IDisposable
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zylafaun.LongAsset." + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { Directory.Delete(_folder, recursive: true); } catch { }
        }

        private MelodyAssetManager Copy()
        {
            var store = new MelodyAssetManager(_folder);
            store.StopWatching();
            return store;
        }

        /// <summary>Four quarter notes a measure; the last measure has three.</summary>
        private static MelodyAsset Long(int measures, bool ametric)
        {
            var bars = ImmutableArray.CreateBuilder<ChannelBar>(measures);
            for (int m = 0; m < measures; m++)
            {
                ChannelBar bar = ametric ? new ChannelBar_AMetricVoice(0, m + 1) : new ChannelBar_Voice(0, m + 1);
                for (int b = 0; b < (m == measures - 1 ? 3 : 4); b++)
                {
                    ulong at = (ulong)b * Q, absolute = (ulong)m * W + at;
                    int pitch = 50 + (m + b) % 20;
                    bar.AddEventDirect(ametric
                        ? new ZyAMNote(at, Q, pitch) { AbsoluteStartTime = absolute }
                        : new ZyNote(at, Q, pitch, 80) { AbsoluteStartTime = absolute });
                }
                bars.Add(bar);
            }
            return new MelodyAsset
            {
                Bars = bars.MoveToImmutable(),
                BarKind = ametric ? SurfaceBarKind.Ametric : SurfaceBarKind.Metric,
                ResourceNameId = "long",
                TimeSignature = new TimeSignature(4, 4),
                TotalChronons = (ulong)measures * W - Q,
            };
        }

        private static InputWorkspace Opened(MelodyAsset asset)
        {
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);
            return vm.AssetWorkspace!;
        }

        private static string Notes(InputWorkspace ws) => string.Join(" ", ws.GetAllNotes()
            .OrderBy(n => n.AbsoluteStartTime).Select(n => $"{n.AbsoluteStartTime}+{n.MetricChronons}:{n.MidiNoteNum}"));

        [Theory]
        [InlineData(129, false)]
        [InlineData(400, false)]
        [InlineData(129, true)]
        [InlineData(400, true)]
        public void AnAssetOfAnyLength_IsOpenedAndSavedWhole(int measures, bool ametric) => OnSta(() =>
        {
            var asset = Long(measures, ametric);
            var ws = Opened(asset);
            Assert.Equal(measures, ws.Measures.Count);
            Assert.Equal(4 * measures - 1, ws.GetAllNotes().Count());
            string before = Notes(ws);

            var (bars, total) = PianoRollViewModel.SnapshotAsset(ws, asset.BarKind, asset.TimeSignature);   // as Save does
            Assert.Equal(asset.TotalChronons, total);
            Copy().Register(asset with { Bars = bars, TotalChronons = total });

            var again = Copy().Get("long")!;
            Assert.Equal(measures, again.Bars.Length);
            Assert.Equal(before, Notes(Opened(again)));
        });

        [Fact]
        public void TheWorkspaceCountsTheMeasuresItHas_ThoseAddedIncluded()
        {
            var ws = new InputWorkspace(measureCount: 300);
            Assert.Equal(300, ws.MeasureCount);
            ws.AppendMeasure();
            ws.InsertMeasureLike(0);
            Assert.Equal(302, ws.MeasureCount);
            Assert.Equal(302 * W, ws.TotalDurationChronons);
            Assert.Equal(1, new InputWorkspace(measureCount: 0).MeasureCount);
        }

        private static void OnSta(Action body)
        {
            Exception? thrown = null;
            var thread = new Thread(() => { try { body(); } catch (Exception ex) { thrown = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (thrown is not null) ExceptionDispatchInfo.Capture(thrown).Throw();
        }
    }
}
