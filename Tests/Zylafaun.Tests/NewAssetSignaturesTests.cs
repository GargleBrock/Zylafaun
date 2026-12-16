using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D475 (his order 2026-11-09): "When I open any of those Piano Roll asset creation
    /// options, it should ask for a time signature and a key signature." The new asset is
    /// built in the meter asked, the key stands at its start, and the asset file keeps the
    /// key. (Save itself writes his real asset file, so it is not run here.)
    /// </summary>
    public class NewAssetSignaturesTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        [Fact]
        public void A_new_asset_stands_in_the_meter_and_key_asked_and_a_loaded_one_gets_its_key_back()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var dMinor = new KeySignature(1, 0, "Minor");   // D minor (letter 1 = D)
                vm.BeginAssetCreation(AssetKind.Motif, "three four", new ZyMeter(new TimeSignature(3, 4)), dMinor);

                var ws = vm.AssetWorkspace!;
                Assert.Equal(new TimeSignature(3, 4), ws.Meter.Signature);
                Assert.All(ws.Measures, m => Assert.Equal(3 * Q, m.Duration));
                Assert.Equal(ws.Measures[0].EndTime, ws.Measures[1].StartTime);
                // The Notation draws each bar's time signature from its meter: before, a bar
                // with no composition had none, and the asset was drawn in 4/4.
                Assert.All(ws.Measures, m => Assert.Equal(new TimeSignature(3, 4), m.Meter!.Signature));
                Assert.Equal(new TimeSignature(3, 4), ws.AppendMeasure().Meter!.Signature);
                Assert.Equal(dMinor, PianoRollViewModel.AssetStartKey(ws));
                Assert.False(vm.HasUnsavedAssetWork);   // the key alone is no unsaved work

                // An asset saved with a key gets it back at its start when opened again.
                var bars = ImmutableArray.CreateBuilder<ChannelBar>();
                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(0, Q, 62, 80, 0, EventSourceKind.User) { AbsoluteStartTime = 0 });
                bars.Add(bar);
                var fSharp = new KeySignature(3, 1, "Major");   // F-sharp major
                vm.LoadMelodyAsset(new MelodyAsset
                {
                    Bars = bars.ToImmutable(),
                    BarKind = SurfaceBarKind.Metric,
                    ResourceNameId = "keyed",
                    TotalChronons = Q,
                    TimeSignature = new TimeSignature(3, 4),
                    KeySignature = fSharp,
                });
                Assert.Equal(fSharp, PianoRollViewModel.AssetStartKey(vm.AssetWorkspace!));
                Assert.Equal(3 * Q, vm.AssetWorkspace!.Measures[0].Duration);
                Assert.Equal(new TimeSignature(3, 4), vm.AssetWorkspace.Measures[0].Meter!.Signature);
                Assert.False(vm.HasUnsavedAssetWork);
            });
        }

        /// <summary>
        /// His report 2026-11-09, "notation mode does not show any key signature": the
        /// Notation took an asset's key from the saved asset's mode only, never from the key
        /// marker standing in the asset, so a new asset was drawn in C.
        /// </summary>
        [Fact]
        public void The_notation_reads_the_key_standing_in_the_asset()
        {
            var ws = new InputWorkspace(measureCount: 2, meter: new ZyMeter(new TimeSignature(3, 4)));
            ws.FillChannelWithRests(ws.DefaultChannel);
            Assert.Equal(0, Zylafaun.Services.Editing.StaffLetterMap
                .ResolveForAsset(ws.Measures, ws.DefaultChannel, 0, null).Signature);   // no key: C

            ws.AddMarker(0, new ZyKeySignature(new KeySignature(1, 0, "Minor")), ws.DefaultChannel);   // D minor
            Assert.Equal(-1, Zylafaun.Services.Editing.StaffLetterMap
                .ResolveForAsset(ws.Measures, ws.DefaultChannel, 0, null).Signature);
            Assert.Equal(-1, Zylafaun.Services.Editing.StaffLetterMap
                .ResolveForAsset(ws.Measures, ws.DefaultChannel, ws.Measures[1].StartTime, null).Signature);
        }

        [Fact]
        public void The_asset_file_keeps_the_key_by_its_name()
        {
            var fSharp = new KeySignature(3, 1, "Major");
            var asset = new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(new ChannelBar_Voice(0, 1)),
                ResourceNameId = "keyed",
                TimeSignature = new TimeSignature(6, 8),
                KeySignature = fSharp,
            };

            var back = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));
            Assert.Equal(fSharp, back.KeySignature);   // F-sharp, not G-flat (D404)
            Assert.Equal(new TimeSignature(6, 8), back.TimeSignature);

            var none = CompositionMapper.FromDto(CompositionMapper.ToDto(asset with { KeySignature = null }));
            Assert.Null(none.KeySignature);
        }

        [Fact]
        public void The_time_signature_list_holds_the_library_and_always_four_four()
        {
            var library = new[]
            {
                new ZyMeter(new TimeSignature(6, 8), label: "6-8_Compound"),
                new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard"),
            };
            var choices = NewAssetNameDialog.MeterChoices(library);
            Assert.Equal(new[] { "3/4", "4/4", "6/8" }, choices.Select(c => c.Display).ToArray());

            Assert.Contains(NewAssetNameDialog.MeterChoices(Array.Empty<ZyMeter>()),
                c => c.Meter.Signature == new TimeSignature(4, 4));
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
