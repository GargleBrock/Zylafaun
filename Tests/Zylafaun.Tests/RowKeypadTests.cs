using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The row keypad (D390, 2026-10-21): the house pad's two palettes, Notes and
    /// Rests/Artifacts (the artifacts since the twenty-third amendment, 2026-11-04), reached
    /// as on the piano roll's pad — the N and R keys, and the palette drop list a right click
    /// opens — with no Chords or Record pages.
    /// </summary>
    public class RowKeypadTests
    {
        [Fact]
        public void ThePadOpensOnNotes_AndRSwitchesItToRests_AndNBack()
        {
            RunOnStaThread(() =>
            {
                var pad = new KeypadControl();
                var staff = new EngravedStaffControl();
                var keypad = new RowKeypad(staff, pad);

                Assert.Equal("ROW · NOTES", pad.CurrentMode.Name);
                Assert.False(keypad.IsRests);

                Assert.True(keypad.TryExecute(KeypadKey.FuncR));
                Assert.Equal("ROW · RESTS/ARTIFACTS", pad.CurrentMode.Name);
                Assert.True(keypad.IsRests);
                // The quarter key carries the quarter rest; D390 twenty-third amendment: the
                // keys the rests leave free carry the artifacts, as on the piano roll's pad.
                Assert.True(pad.CurrentMode.KeyDefinitions.ContainsKey(KeypadKey.Num4));
                foreach (var artifact in KeypadDurationLayout.Artifacts)
                    Assert.True(pad.CurrentMode.KeyDefinitions.ContainsKey(artifact.Key), $"artifact key {artifact.Key}");

                Assert.True(keypad.TryExecute(KeypadKey.FuncN));
                Assert.Equal("ROW · NOTES", pad.CurrentMode.Name);
            });
        }

        [Fact]
        public void ThePaletteList_OffersNotesAndRestsArtifacts_AndNothingElse()
        {
            RunOnStaThread(() =>
            {
                var pad = new KeypadControl();
                var staff = new EngravedStaffControl();
                _ = new RowKeypad(staff, pad);

                var entries = (pad.ModePaletteList.ItemsSource as IEnumerable<string>)?.ToList();
                Assert.NotNull(entries);
                Assert.Equal(new[] { "Notes", "Rests/Artifacts" }, entries);

                // The piano roll's other palettes are declined.
                Assert.False(pad.CurrentMode.KeyDefinitions.ContainsKey(KeypadKey.FuncH));
                Assert.False(pad.CurrentMode.KeyDefinitions.ContainsKey(KeypadKey.FuncM));
            });
        }

        [Fact]
        public void TheLaneList_OffersTheFiveStreamTerms_AndShowsTheSavedOne()
        {
            RunOnStaThread(() =>
            {
                var pad = new KeypadControl();
                var staff = new EngravedStaffControl();
                _ = new RowKeypad(staff, pad);

                // D390 fifth amendment: the list in the lane's place, on both palettes.
                var list = pad.CurrentMode.LaneList;
                Assert.NotNull(list);
                Assert.Equal(new[] { "Insert", "Insert all", "Resize", "Resize all", "Overwrite", "Decompose" }, list!.Entries);
                Assert.Equal(Zylafaun.Services.Settings.RowStreamModeSetting.NameOf(Zylafaun.Services.Settings.RowStreamModeSetting.Read()), list.Selected);
                Assert.Equal(list.Selected, pad.LaneListSelected);

                pad.ExecuteKey(KeypadKey.FuncR);
                Assert.Equal(list.Entries, pad.CurrentMode.LaneList!.Entries);
            });
        }

        // The pad's markup reads the house brushes and styles from the application's
        // resources, which a test host has not loaded: an Application is made once and
        // the app's style dictionaries merged into it, as App.xaml does.
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        private static void RunOnStaThread(ThreadStart testBody)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try { EnsureApplicationResources(); testBody(); }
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
