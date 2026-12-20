using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D494: the window asked when a time signature is changed over bars holding music —
    /// Erase, Push by X bars (move all channels), Re-bar; with an edit span active, the voices.
    /// </summary>
    public class MeterChangeChoiceDialogTests
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        [Fact]
        public void Nothing_is_chosen_until_he_picks_and_a_push_carries_its_count_and_its_tick()
        {
            RunOnStaThread(() =>
            {
                var d = new MeterChangeChoiceDialog(9, 24, "3/4");
                Assert.False(d.CanApply);
                Assert.Empty(d.VoiceInputs);
                Assert.Equal("16", d.PushBarsInput.Text);
                Assert.True(d.PushAllInput.IsChecked);

                d.Choose(MeterRewriteMode.Push);
                Assert.True(d.CanApply);
                d.PushBarsInput.Text = "4";
                d.PushAllInput.IsChecked = false;
                Assert.True(d.TryAccept());
                Assert.Equal(MeterRewriteMode.Push, d.Mode);
                Assert.Equal(4, d.PushBars);
                Assert.False(d.PushAllChannels);
                Assert.Null(d.Channels);
            });
        }

        [Fact]
        public void With_an_edit_span_the_voices_are_listed_those_holding_music_ticked()
        {
            RunOnStaThread(() =>
            {
                var d = new MeterChangeChoiceDialog(3, 3, "6/8",
                    new[] { (1, "Soprano", true), (2, "Alto", false), (3, "Bass", true) });
                Assert.Equal(new[] { 1, 2, 3 }, d.VoiceInputs.Select(v => v.Channel));
                Assert.Equal(new bool?[] { true, false, true }, d.VoiceInputs.Select(v => v.Box.IsChecked));

                d.Choose(MeterRewriteMode.Rebar);
                foreach (var (_, box) in d.VoiceInputs) box.IsChecked = false;
                Assert.False(d.CanApply);   // no voice, nothing to act on
                d.VoiceInputs[1].Box.IsChecked = true;
                Assert.True(d.TryAccept());
                Assert.Equal(MeterRewriteMode.Rebar, d.Mode);
                Assert.Equal(new[] { 2 }, d.Channels);
            });
        }

        /// <summary>D596: the choice after Re-bar.</summary>
        [Fact]
        public void Re_bar_and_follow_the_new_accents_is_a_choice_of_its_own()
        {
            RunOnStaThread(() =>
            {
                var d = new MeterChangeChoiceDialog(7, 12, "3/4");
                d.Choose(MeterRewriteMode.RebarAndFollowAccents);
                Assert.True(d.CanApply);
                Assert.True(d.TryAccept());
                Assert.Equal(MeterRewriteMode.RebarAndFollowAccents, d.Mode);
            });
        }
    }
}
