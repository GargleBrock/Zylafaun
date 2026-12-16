using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D520 fifth amendment (his words 2026-11-18, "I'm doing this in assets and not a
    /// composition, but it should work either way"): in an asset the Save button lights when
    /// the Tempo line is changed, and a voice's velocity range scale is kept by the asset —
    /// the number on the workspace's voice record, each note's set velocity on the note — and
    /// comes back when the asset is opened again.
    /// </summary>
    public class AssetRangeScaleTests
    {
        private static MelodyAsset AssetWithScaledVoice(double rangeScale)
        {
            ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var bar = new ChannelBar_Voice(0, 1);
            int[] played = { 50, 80, 110 };
            int[] set = { 60, 80, 100 };
            for (int i = 0; i < played.Length; i++)
            {
                var note = new ZyNote(q * (ulong)i, q, 60 + i, played[i], 0, EventSourceKind.User)
                {
                    AbsoluteStartTime = q * (ulong)i,
                    SetVelocity = rangeScale != 0.0 ? set[i] : null,
                };
                bar.AddEventDirect(note);
            }
            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "range-scale-asset",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                VelocityRangeScale = rangeScale,
            };
        }

        [Fact]
        public void The_voice_range_scale_and_the_set_velocities_survive_the_asset_file()
        {
            var asset = AssetWithScaledVoice(0.5);
            var dto = CompositionMapper.ToDto(asset);
            Assert.Equal(0.5, dto.VelocityRangeScale);
            var restored = CompositionMapper.FromDto(dto);
            Assert.Equal(0.5, restored.VelocityRangeScale);
            Assert.Equal(new int?[] { 60, 80, 100 },
                restored.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.StartTime).Select(n => n.SetVelocity));

            // At 0 nothing is written, as in every asset file before this amendment.
            var plain = CompositionMapper.ToDto(AssetWithScaledVoice(0.0));
            Assert.Null(plain.VelocityRangeScale);
            Assert.Equal(0.0, CompositionMapper.FromDto(plain).VelocityRangeScale);
        }

        [Fact]
        public void An_opened_asset_keeps_its_range_scale_and_its_save_light_counts_the_tempo_line()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(AssetWithScaledVoice(0.5));
                var ws = vm.AssetWorkspace!;
                Assert.True(vm.IsAssetMode);

                // The number comes back onto the voice record, each note's set velocity with it.
                Assert.Equal(0.5, VelocityRangeScale.Of(ws.VoiceRecord));
                var notes = ws.GetAllEvents().OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
                Assert.Equal(new int?[] { 60, 80, 100 }, notes.Select(n => n.SetVelocity));
                Assert.Equal(new[] { 50, 80, 110 }, notes.Select(n => n.Velocity));
                Assert.False(vm.SaveLightLit, "an asset just opened holds nothing unsaved");

                // The Tempo lane, as the view lays it: its curve as it stands is the baseline.
                var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1, 0, 1), StartPositionEx.Create(2, 1, 0, 1));
                var tempo = new PiecewiseCurve(domain, new[]
                {
                    new MeteredAnchor(StartPositionEx.Create(1, 1, 0, 1), 0.4),
                    new MeteredAnchor(StartPositionEx.Create(2, 1, 0, 1), 0.4),
                }) { Title = "Tempo" };
                var lanes = new List<(string, IPiecewiseMeteredCurve)> { (Composition.TempoCurveName, tempo) };
                vm.AssetFunctionCurveCapture = () => lanes;
                vm.TakeAssetCurvesBaseline();
                Assert.False(vm.SaveLightLit);

                // His check: tempo points moved in an asset light the Save button.
                tempo.SetAnchor(1, new MeteredAnchor(StartPositionEx.Create(2, 1, 0, 1), 0.9));
                vm.RefreshSaveLight();   // what the view's timer does
                Assert.True(vm.SaveLightLit, "a moved tempo point is unsaved work");
                Assert.True(vm.HasUnsavedAssetWork, "leaving the asset would lose it");

                // Put back as saved: the light goes out again.
                tempo.SetAnchor(1, new MeteredAnchor(StartPositionEx.Create(2, 1, 0, 1), 0.4));
                vm.RefreshSaveLight();
                Assert.False(vm.SaveLightLit);

                // With no lanes laid (the roll showing a composition) the curves are not read.
                tempo.SetAnchor(1, new MeteredAnchor(StartPositionEx.Create(2, 1, 0, 1), 0.7));
                lanes.Clear();
                vm.RefreshSaveLight();
                Assert.False(vm.SaveLightLit, "no lanes laid: the asset counts by its notes alone");

                // The voice's range scale moved by the Alt+click slider is unsaved work too.
                VelocityRangeScale.Set(ws.VoiceRecord, notes.Cast<ChannelEvent>().ToList(), 0.0);
                vm.RefreshSaveLight();
                Assert.True(vm.SaveLightLit, "a changed range scale is unsaved work");
                Assert.Equal(new[] { 60, 80, 100 }, notes.Select(n => n.Velocity));
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
