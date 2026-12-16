using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D478 (his words 2026-11-09): "the save button should be tied to the content of
    /// the Piano Roll. If I'm in an asset and have changed it, and then switch back to
    /// Composition Mode where nothing has been changed, the highlight should go out. And it
    /// should highlight again when I enter asset mode that has any unsaved changes."
    /// </summary>
    public class SaveLightTests
    {
        [Fact]
        public void The_save_light_follows_the_content_the_roll_shows()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var announced = new List<bool>();
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(PianoRollViewModel.SaveLightLit)) announced.Add(vm.SaveLightLit);
                };

                // A composition exists only in memory until it is written, so it is unsaved
                // from the start (his order 2026-08-30) and the light is on; its save puts it out.
                var piece = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                vm.Composition = piece;
                Assert.True(vm.IsCompositionMode);
                Assert.True(vm.SaveLightLit);
                piece.MarkSaved();
                Assert.False(vm.SaveLightLit);
                Assert.Equal(new[] { true, false }, announced);

                // A fresh asset holds no unsaved work; a note written into it does.
                vm.BeginAssetCreation(AssetKind.Motif, "lit", new ZyMeter(new TimeSignature(4, 4)), new KeySignature(0, 0, "Major"));
                Assert.True(vm.IsAssetMode);
                Assert.False(vm.SaveLightLit);
                Assert.NotNull(vm.InputWorkspace!.AddNote(0UL, 64, MetricLength.Quarter));
                vm.RefreshSaveLight();   // what the view's timer does
                Assert.True(vm.SaveLightLit);
                Assert.Equal(true, announced[^1]);

                // Back to the composition, which has nothing unsaved: the light goes out,
                // though the asset's notes are still set aside unsaved.
                vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
                Assert.True(vm.HasSetAsideAsset);
                Assert.False(vm.SaveLightLit);
                Assert.Equal(false, announced[^1]);

                // Into the asset again: lit again.
                vm.Mode = PianoRollViewModel.PianoRollMode.Asset;
                Assert.True(vm.SaveLightLit);
                Assert.Equal(true, announced[^1]);

                // The studio's structural edits count on the asset's side only.
                vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
                vm.StudioHoldsUnsavedEdits = true;
                Assert.False(vm.SaveLightLit);
                vm.Mode = PianoRollViewModel.PianoRollMode.Asset;
                Assert.True(vm.SaveLightLit);
                vm.StudioHoldsUnsavedEdits = false;
                Assert.True(vm.SaveLightLit, "the asset's own unsaved note still lights it");

                // A change to the composition lights it in Composition mode, announced by the
                // composition itself; Performance mode shows the composition too.
                vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
                Assert.False(vm.SaveLightLit);
                piece.Title = "renamed";
                Assert.True(piece.HasUnsavedChanges);
                Assert.True(vm.SaveLightLit);
                Assert.Equal(true, announced[^1]);
                vm.Mode = PianoRollViewModel.PianoRollMode.Performance;
                Assert.True(vm.SaveLightLit);
                piece.MarkSaved();
                Assert.False(vm.SaveLightLit);
                Assert.Equal(false, announced[^1]);
            });
        }

        /// <summary>
        /// D506 (his words 2026-11-15): "Loading a new composition should not set the dirty
        /// flag to true. Only altering what's in the object after it was loaded." Measured
        /// cause: the flat tempo line the roll lays under a piece that has none marked it
        /// changed. A saved piece stays saved; an unsaved one stays unsaved; a real edit after
        /// it still counts.
        /// </summary>
        [Fact]
        public void Laying_the_default_tempo_line_on_opening_is_not_an_edit()
        {
            var piece = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            piece.MarkSaved();   // as a file just opened
            var foundation = Assert.Single(piece.GetChannelsByHierarchy(), c => c.HierarchyLevel == 0);
            Assert.False(piece.TryGetFunctionCurve(foundation.ChannelIndex, "tempo", out _));

            Zylafaun.Views.PianoRollView.LayDefaultTempoCurve(piece);
            Assert.True(piece.TryGetFunctionCurve(foundation.ChannelIndex, "tempo", out _), "the line is laid");
            Assert.False(piece.HasUnsavedChanges, "opening a saved piece leaves it saved");

            piece.Title = "edited after opening";
            Assert.True(piece.HasUnsavedChanges, "a change after opening counts");

            var unsaved = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            Assert.True(unsaved.HasUnsavedChanges);
            Zylafaun.Views.PianoRollView.LayDefaultTempoCurve(unsaved);
            Assert.True(unsaved.HasUnsavedChanges, "a piece never saved stays unsaved");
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
