using System;
using System.Linq;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;
using Zylafaun.Views;
using Zylafaun.Views.Controls.ContrapuntalStyleSelector;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling C155 (2026-11-24): a value changed in the style library is the style's
    /// value from then on. The Counterpoint Agent Studio's refinement drawer shows the
    /// style's method, interval table and rule weights, and Audit and Save read the
    /// drawer as his changes from the style's values in force; so when the library
    /// changes, the drawer takes the style's new values where he had not moved them.
    /// </summary>
    public class StudioFollowsTheStyleLibraryTests
    {
        private const string Late = StyleSettingsPresets.Palestrina;
        private const string Collection = StyleSettingsPresets.LateRenaissancePolyphony;

        [Fact]
        public void A_rule_weight_changed_in_the_library_is_shown_in_the_Studios_drawer_and_restored_with_the_defaults()
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var studio = new ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                studio.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));
                    studio.IdiomBar.IsOpen = true;
                    Pump();
                    studio.BaseIdiomCombo.SelectedItem = "Diatonic Modality";
                    Pump();
                    studio.StyleTimeline.CurrentYear = 1575;
                    Pump();
                    // C155 ninth amendment: found through the category Late Renaissance polyphony.
                    studio.SelectStyle(Late);
                    Pump();
                    Assert.Equal(Late, studio.StyleLabel);
                    Assert.Equal(StyleLibrary.Palestrina, studio.StyleShown);

                    var drawer = Assert.IsType<StyleRefinementPanel>(studio.ConfigureStyleBar.DrawerContent);
                    var shipped = StyleSettingsPresets.ShippedFor(Late)!;
                    // Picking the style set the drawer from the style's values.
                    Assert.Empty(drawer.DeviationsFrom(shipped.RuleWeightSettings));
                    Assert.True(shipped.RuleWeightSettings.TryGetValue(ModalRuleKeys.PassingTone, out double before));
                    double changed = before == 50 ? 40 : 50;

                    Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, "RuleWeightSettings/" + ModalRuleKeys.PassingTone, changed));
                    Pump();
                    var inForce = StyleSettingsPresets.For(Late)!;
                    Assert.Equal(changed, inForce.RuleWeightSettings[ModalRuleKeys.PassingTone]);
                    // The drawer shows the style's new value: it holds no change of his from the values in force,
                    Assert.Empty(drawer.DeviationsFrom(inForce.RuleWeightSettings));
                    // and differs from the shipped values in that one weight.
                    var fromShipped = Assert.Single(drawer.DeviationsFrom(shipped.RuleWeightSettings));
                    Assert.Equal((ModalRuleKeys.PassingTone, changed), (fromShipped.Key, fromShipped.Value));

                    // A value the drawer does not show leaves the drawer as it is.
                    Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
                    Pump();
                    Assert.Empty(drawer.DeviationsFrom(StyleSettingsPresets.For(Late)!.RuleWeightSettings));

                    // Restore Defaults brings the shipped weight back into the drawer.
                    Assert.Equal(2, StyleLibrary.Current.RestoreDefaults(StyleLibrary.Palestrina));
                    Pump();
                    Assert.Empty(drawer.DeviationsFrom(shipped.RuleWeightSettings));
                }
                finally
                {
                    StyleLibrary.Current.RestoreDefaults(StyleLibrary.Palestrina);
                    studio.Close();
                }
            });
        }

        /// <summary>
        /// C155 ninth amendment (2026-12-12, his "Counterpoint Agent Studio still has this
        /// substyle field. Fix that."): the Studio has no Substyle list. Its Style list
        /// holds styles and style categories; Late Renaissance polyphony is a category
        /// whose list holds Palestrina, Lassus (C155 tenth amendment), and Byrd greyed; the style picked there
        /// is what the Style box shows, the Configure Style bar names and the Style Library
        /// button opens, and the name the agent is composed and saved under (D599 third amendment).
        /// </summary>
        [Fact]
        public void The_Studio_has_no_Substyle_list_and_Late_Renaissance_polyphony_is_a_category_of_its_Style_list()
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var studio = new ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                studio.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));
                    studio.IdiomBar.IsOpen = true;
                    Pump();
                    studio.BaseIdiomCombo.SelectedItem = "Diatonic Modality";
                    Pump();
                    studio.StyleTimeline.CurrentYear = 1575;
                    Pump();

                    Assert.Null(studio.FindName("SubstyleCombo"));
                    Assert.True(studio.StyleCombo.SubmenuPickIsValue);
                    // Nothing is picked for the user.
                    Assert.Null(studio.StyleShown);
                    Assert.Null(studio.StyleLabel);

                    // The category is an entry that opens a list of its styles; it is no
                    // plain entry of the Style list.
                    var category = Assert.Single(studio.StyleCombo.Items.OfType<Zylafaun.Views.Controls.DropListSubmenu>(),
                        c => c.Label == Collection);
                    Assert.DoesNotContain(Collection, studio.StyleCombo.Items.OfType<string>());
                    Assert.Equal(new[] { StyleLibrary.Palestrina, StyleLibrary.Byrd, StyleLibrary.Lassus, StyleLibrary.Gesualdo },
                        category.Entries.Select(e => e.ToString()).ToArray());
                    Assert.IsType<string>(category.Entries[0]);
                    Assert.IsType<Zylafaun.Views.Controls.DropListGreyedEntry>(category.Entries[1]);
                    Assert.IsType<string>(category.Entries[2]);

                    // A style of the category, picked: the box shows it, the bar names it,
                    // and it is the agent's style; the category's name is not.
                    studio.SelectStyle(StyleLibrary.Palestrina);
                    Pump();
                    Assert.Equal(StyleLibrary.Palestrina, studio.StyleShown);
                    Assert.Equal(StyleLibrary.Palestrina, studio.StyleCombo.PickedEntry as string);
                    Assert.Null(studio.StyleCombo.SelectedItem);
                    Assert.Equal(Late, studio.StyleLabel);
                    Assert.Equal("Configure Style: Palestrina Refinement", studio.ConfigureStyleBar.Title);
                    Assert.Equal(Late, studio.CaptureStudioState().StyleComboSelection);

                    // A greyed style cannot be picked: nothing changes.
                    studio.SelectStyle(StyleLibrary.Byrd);
                    Pump();
                    Assert.Equal(StyleLibrary.Palestrina, studio.StyleShown);

                    // C155 tenth amendment: Lassus picked is Lassus in the box, on the bar and in
                    // the agent, and stays picked while the wheel turns within the category's years.
                    studio.SelectStyle(StyleLibrary.Lassus);
                    Pump();
                    Assert.Equal(StyleLibrary.Lassus, studio.StyleShown);
                    Assert.Equal(StyleLibrary.Lassus, studio.StyleLabel);
                    Assert.Equal("Configure Style: Lassus Refinement", studio.ConfigureStyleBar.Title);
                    Assert.Equal(StyleLibrary.Lassus, studio.CaptureStudioState().StyleComboSelection);
                    foreach (int year in new[] { 1555, 1590, 1575 })
                    {
                        studio.StyleTimeline.CurrentYear = year;
                        Pump();
                        Assert.Equal((StyleLibrary.Lassus, StyleLibrary.Lassus), (studio.StyleShown, studio.StyleLabel));
                    }
                    studio.SelectStyle(StyleLibrary.Palestrina);
                    Pump();
                    Assert.Equal((StyleLibrary.Palestrina, Late), (studio.StyleShown, studio.StyleLabel));

                    // A style of the list itself, if the year shows one: the box shows it
                    // and it is the agent's style.
                    if (studio.StyleCombo.Items.OfType<string>().FirstOrDefault() is { } plain)
                    {
                        studio.SelectStyle(plain);
                        Pump();
                        Assert.Equal(plain, studio.StyleShown);
                        Assert.Equal(plain, studio.StyleLabel);
                        Assert.Equal($"Configure Style: {plain} Refinement", studio.ConfigureStyleBar.Title);
                    }

                    // The category's own name picks nothing: the style that stood stays.
                    studio.SelectStyle(StyleLibrary.Gesualdo);
                    Pump();
                    studio.SelectStyle(Collection);
                    Pump();
                    Assert.Equal((StyleLibrary.Gesualdo, StyleLibrary.Gesualdo), (studio.StyleShown, studio.StyleLabel));

                    // Scrubbed to a year whose list does not hold the style, the box is
                    // empty; scrubbed back, nothing is picked for the user.
                    studio.StyleTimeline.CurrentYear = 1200;
                    Pump();
                    Assert.Null(studio.StyleShown);
                    Assert.Null(studio.StyleLabel);
                    Assert.Equal("Configure Style Refinement", studio.ConfigureStyleBar.Title);

                    // Emptied by code.
                    studio.StyleTimeline.CurrentYear = 1575;
                    Pump();
                    studio.SelectStyle(Late);
                    Pump();
                    studio.SelectStyle(null);
                    Pump();
                    Assert.Null(studio.StyleShown);
                    Assert.Null(studio.StyleLabel);
                }
                finally
                {
                    studio.Close();
                }
            });
        }

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void Wait(TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = time };
            stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
