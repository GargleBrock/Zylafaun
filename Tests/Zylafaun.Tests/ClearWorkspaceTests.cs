using System;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Clear button ("∅") empties every view. These pin the composition half of
    /// that, which used to be missed: a piece loaded as a COMPOSITION — an audited
    /// counterpoint result, or a piece opened from file — survived Clear because
    /// only the asset workspace was replaced.
    /// </summary>
    public class ClearWorkspaceTests
    {
        [Fact]
        public void ClearWorkspace_ReleasesTheLoadedComposition()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel
                {
                    Composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4)
                };
                Assert.True(vm.HasComposition);

                bool clearedRaised = false;
                vm.WorkspaceCleared += (_, _) => clearedRaised = true;

                vm.ClearWorkspaceCommand.Execute(null);

                Assert.Null(vm.Composition);
                Assert.False(vm.HasComposition);
                Assert.False(vm.ShowOpenDeepChannelsLane);
                Assert.True(clearedRaised);
                Assert.Equal(PianoRollViewModel.PianoRollMode.Composition, vm.Mode);
            });
        }

        [Fact]
        public void ClearWorkspaceContent_ReleasesTheCompositionWithoutAnAssetWorkspace()
        {
            // The studio's Reset path calls ClearWorkspaceContent directly. Before the
            // fix its whole body sat inside "if (_assetWorkspace != null)", so with no
            // asset workspace present nothing was released at all.
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel
                {
                    Composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4)
                };

                vm.ClearWorkspaceContent();

                Assert.Null(vm.Composition);
                Assert.False(vm.IsActiveAssetAmetric);
                Assert.False(vm.IsActiveAssetGregorian);
            });
        }

        private static void RunOnStaThread(ThreadStart testBody)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try { testBody(); }
                catch (Exception ex) { exception = ex; }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (exception is not null)
                throw new Xunit.Sdk.XunitException(exception.ToString());
        }
    }
}
