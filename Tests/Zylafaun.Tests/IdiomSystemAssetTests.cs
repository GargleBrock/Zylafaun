using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Services;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests;

/// <summary>
/// D576 (his order 2026-12-12): "When we install an idiom, it should be recorded in system
/// assets. The idiom asset type occurs only as a system asset, not in user assets." The
/// test run keeps the store in a folder of its own (TestApplication), never in the user's.
/// </summary>
public class IdiomSystemAssetTests
{
    private static Idiom Diatonic() => new(
        System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        IdiomOrigin.UserSpecified("D"), Syntax.DiatonicModalTempered);

    private static string UniqueName(string stem) => stem + " " + Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public void The_test_run_keeps_the_store_out_of_the_users_System_Assets()
    {
        Assert.NotNull(IdiomAssetRegistry.StorageFolderOverride);
        Assert.Contains("ZylafaunTests", IdiomAssetRegistry.StorageFolderOverride);
    }

    [Fact]
    public void A_recorded_idiom_is_the_ID_record_without_the_ID_and_reads_back_whole()
    {
        var record = new CompositionIdiomSet()[1];
        record.Name = "Mass";
        record.Idiom = Diatonic();
        record.StyleName = "Palestrina";
        record.Weight = 0.75;

        var asset = IdiomAsset.From(record, "Diatonic Modal");
        Assert.Equal("Mass", asset.Name);
        Assert.Equal("Diatonic Modal", asset.IdiomName);
        Assert.Equal("Palestrina", asset.StyleName);
        Assert.Equal(0.75, asset.Weight);
        Assert.Equal("Diatonic Modal  ·  Palestrina  ·  0 attributes", asset.DescribeBriefly());

        var read = IdiomAssetRegistry.Deserialize(IdiomAssetRegistry.Serialize(new[] { asset })).Single();
        Assert.True(read.SameContentAs(asset));
        Assert.Equal(nameof(Syntax.DiatonicModalTempered), read.Idiom.SystemKind);

        // The time of recording is not content; the weight is.
        var later = IdiomAsset.From(record, "Diatonic Modal");
        later.RecordedUtc = asset.RecordedUtc.AddHours(1);
        Assert.True(later.SameContentAs(asset));
        record.Weight = 0.5;
        Assert.False(IdiomAsset.From(record, "Diatonic Modal").SameContentAs(asset));
    }

    [Fact]
    public void The_store_records_replaces_and_deletes_by_name()
    {
        var store = IdiomAssetRegistry.Instance;
        string name = UniqueName("Store");
        int changes = 0;
        EventHandler counted = (_, _) => Interlocked.Increment(ref changes);
        store.IdiomsChanged += counted;
        try
        {
            Assert.False(store.Record(new IdiomAsset { Name = "  " }));
            Assert.True(store.Record(new IdiomAsset { Name = name, IdiomName = "12-Tone Row", StyleName = "Motivic" }));
            Assert.True(store.Contains(name));
            Assert.Equal("Motivic", store.Get(name)!.StyleName);
            Assert.Contains(store.GetAll(), i => i.Name == name);

            Assert.True(store.Record(new IdiomAsset { Name = name, IdiomName = "12-Tone Row", StyleName = "Serial" }));
            Assert.Equal("Serial", store.Get(name)!.StyleName);
            Assert.Single(store.GetAll(), i => i.Name == name);

            Assert.True(store.Delete(name));
            Assert.False(store.Contains(name));
            Assert.False(store.Delete(name));
            Assert.True(changes >= 3);
        }
        finally
        {
            store.IdiomsChanged -= counted;
            store.Delete(name);
        }
    }

    [Fact]
    public void Install_records_the_idiom_in_System_Assets_and_asks_before_replacing_another_idioms_record()
    {
        RunOnStaThread(() =>
        {
            var store = IdiomAssetRegistry.Instance;
            string name = UniqueName("Installed");
            string taken = UniqueName("Taken");
            var dialog = OffScreen();
            var asked = new List<string>();
            bool answer = false;
            dialog.ReplaceIdiomAssetAskOverride = question => { asked.Add(question); return answer; };
            dialog.Show();
            try
            {
                Pump();

                // A new idiom, installed: recorded under its name, nothing asked.
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;
                editor.DefinitionName = name;
                editor.IdiomComboBox.SelectedIndex = 0;   // Diatonic Modal
                Pump();
                PickPalestrina(editor);
                Click(editor.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));

                var recorded = store.Get(name);
                Assert.NotNull(recorded);
                Assert.Equal("Diatonic Modal", recorded!.IdiomName);
                Assert.Equal("Palestrina", recorded.StyleName);
                Assert.Equal(1.0, recorded.Weight);
                Assert.Empty(asked);

                // The same idiom opened again, its weight changed, installed: its own
                // record is replaced, nothing asked.
                Click(dialog.IdiomButton1);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                Assert.True(dialog.IdiomBar.IsOpen);
                editor.WeightSlider.Value = 0.5;
                Click(editor.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Equal(0.5, store.Get(name)!.Weight);
                Assert.Empty(asked);

                // A second idiom under a name System Assets already holds for a
                // different idiom: the question comes BEFORE the install (D576 fourth
                // amendment). Change the Name: nothing installed, the old record kept,
                // the bar still open.
                store.Record(new IdiomAsset { Name = taken, IdiomName = "12-Tone Row", StyleName = "Motivic", Weight = 1 });
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                editor.DefinitionName = taken;
                editor.IdiomComboBox.SelectedIndex = 0;
                Pump();
                PickPalestrina(editor);
                answer = false;
                Click(editor.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Single(asked);
                Assert.Contains(taken, asked[0]);
                Assert.Equal("Motivic", store.Get(taken)!.StyleName);
                Assert.True(dialog.IdiomBar.IsOpen);
                Assert.False(dialog.IdiomSet.IsAssigned(1));

                // Install again, Replace It: installed, and the record is this idiom's.
                answer = true;
                Click(editor.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Equal(2, asked.Count);
                Assert.Equal("Palestrina", store.Get(taken)!.StyleName);
                Assert.False(dialog.IdiomBar.IsOpen);
                Assert.Equal(taken, dialog.IdiomSet[1].Name);
            }
            finally
            {
                dialog.Close();
                store.Delete(name);
                store.Delete(taken);
            }
        });
    }

    /// <summary>The Assets panel: an Idioms lane among the system assets, none among the
    /// composition's.</summary>
    [Fact]
    public void The_Assets_panel_lists_idioms_among_the_system_assets_only()
    {
        RunOnStaThread(() =>
        {
            var store = IdiomAssetRegistry.Instance;
            string name = UniqueName("Listed");
            store.Record(new IdiomAsset { Name = name, IdiomName = "Diatonic Modal", StyleName = "Palestrina" });
            try
            {
                var panel = new AssetExplorer();
                panel.RefreshSystemAssets();
                panel.RefreshCompositionAssets();

                var system = ((ListCollectionView)panel.SystemAssetsList.ItemsSource).Cast<AssetListItem>().ToList();
                var row = Assert.Single(system, i => i.Category == AssetCategory.Idioms && !i.IsPlaceholder && i.Id == name);
                Assert.Equal("Idioms", row.GroupName);
                Assert.Equal("Diatonic Modal  ·  Palestrina  ·  0 attributes", row.Detail);

                var composition = ((ListCollectionView)panel.CompositionAssetsList.ItemsSource).Cast<AssetListItem>().ToList();
                Assert.DoesNotContain(composition, i => i.Category == AssetCategory.Idioms);
            }
            finally { store.Delete(name); }
        });
    }

    /// <summary>
    /// D576 second amendment (his order 2026-12-12): "Add a lane between the Idiom ID lane
    /// and the Idiom Droplet lane, and place two radio buttons in that lane. The first should
    /// be labeled "Load Installed Idiom." The second radio button should be labeled "Define New
    /// Idiom." Remove the Idiom Assets button in the bottom lane." Third amendment (his word
    /// 2026-12-16, "Good idea. Do that."): under Load Installed Idiom the Idiom list holds the
    /// installed idioms, and a pick there loads a copy of one into the editor.
    /// </summary>
    [Fact]
    public void Load_Installed_Idiom_lists_the_installed_idioms_in_the_Idiom_list_and_Define_New_Idiom_puts_the_base_idioms_back()
    {
        RunOnStaThread(() =>
        {
            // A second recorded idiom, on another base idiom, to load over the first.
            string other = UniqueName("Other");
            var otherRecord = new CompositionIdiomSet()[0];
            otherRecord.Name = other;
            otherRecord.Idiom = new Idiom(
                System.Collections.Immutable.ImmutableArray.Create(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11),
                IdiomOrigin.UserSpecified("C"), Syntax.ToneRow);
            otherRecord.StyleName = "Motivic";
            IdiomAssetRegistry.Instance.Record(IdiomAsset.From(otherRecord, "12-Tone Row"));

            // The recorded idiom, made as the user makes one: installed in one
            // composition's window. Palestrina, weight 0.6, one attribute.
            string name = UniqueName("Recorded");
            var sourceAttribute = new Zylafaun.Models.Sketch.ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode };
            var first = OffScreen();
            first.Show();
            try
            {
                Pump();
                Click(first.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                first.IdiomSpecPanel.DefinitionName = name;
                first.IdiomSpecPanel.IdiomComboBox.SelectedIndex = 0;
                Pump();
                PickPalestrina(first.IdiomSpecPanel);
                first.IdiomSpecPanel.WeightSlider.Value = 0.6;
                Assert.True(first.IdiomSpecPanel.TryAddAttribute(sourceAttribute));
                Click(first.IdiomSpecPanel.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
            }
            finally { first.Close(); }
            var asset = IdiomAssetRegistry.Instance.Get(name);
            Assert.NotNull(asset);

            // A second composition's window.
            var dialog = OffScreen();
            dialog.Show();
            try
            {
                Pump();
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;
                var load = editor.LoadInstalledIdiomRadio;
                var define = editor.DefineNewIdiomRadio;
                var notices = new List<string>();
                var asked = new List<string>();
                var loadAsked = new List<string>();
                editor.NoticeSink = notices.Add;
                editor.FillAskOverride = question => { asked.Add(question); return true; };
                editor.LoadAskOverride = question => { loadAsked.Add(question); return false; };

                // The lane: under the Idiom ID lane, over the Idiom list; the first label at
                // the lane labels' left edge, the second ending at the Name box's right edge,
                // the two not touching. The bottom lane has no Idiom Assets button.
                Assert.Equal("Load Installed Idiom", load.Content);
                Assert.Equal("Define New Idiom", define.Content);
                Assert.True(TopIn(load, editor) >= TopIn(editor.IdiomIdButton1, editor) + editor.IdiomIdButton1.ActualHeight);
                Assert.True(TopIn(load, editor) + load.ActualHeight <= TopIn(editor.IdiomComboBox, editor));
                Assert.Equal(TopIn(load, editor), TopIn(define, editor), 0.6);
                Assert.Equal(EdgeIn(editor.EditorBlock, editor), EdgeIn(load, editor), 0.6);
                Assert.Equal(EdgeIn(editor.DefinitionNameTextBox, editor) + editor.DefinitionNameTextBox.ActualWidth,
                    EdgeIn(define, editor) + define.ActualWidth, 0.6);
                Assert.True(EdgeIn(load, editor) + load.ActualWidth + 6 <= EdgeIn(define, editor),
                    $"the two radio buttons crowd each other: {EdgeIn(load, editor) + load.ActualWidth:0.0} and {EdgeIn(define, editor):0.0}");
                Assert.Null(editor.FindName("IdiomAssetsButton"));

                // A new idiom starts on Define New Idiom, the Idiom list holding the base
                // idioms.
                Assert.True(load.IsEnabled);
                Assert.True(define.IsEnabled);
                Assert.True(define.IsChecked);
                Assert.False(load.IsChecked);
                Assert.Equal(new[] { "Diatonic Modal", "12-Tone Row", "Free Chromaticism" }, Listed(editor));

                // Load Installed Idiom: the Idiom list holds the installed idioms by name, none
                // selected, and drops open; nothing asked, nothing being entered.
                Pick(load);
                Assert.True(load.IsChecked);
                Assert.Contains(name, Listed(editor));
                Assert.Contains(other, Listed(editor));
                Assert.DoesNotContain("Diatonic Modal", Listed(editor));
                Assert.Equal(-1, editor.IdiomComboBox.SelectedIndex);
                Assert.Equal(string.Empty, editor.IdiomName);
                Assert.True(editor.IdiomComboBox.IsDropDownOpen);
                editor.IdiomComboBox.IsDropDownOpen = false;
                Pump();
                Assert.Empty(loadAsked);

                // Define New Idiom with nothing loaded: the base idioms back, nothing asked.
                Pick(define);
                Assert.True(define.IsChecked);
                Assert.Equal(new[] { "Diatonic Modal", "12-Tone Row", "Free Chromaticism" }, Listed(editor));

                // Something entered: Load Installed Idiom asks before it empties the bar.
                // "Keep It" stays on Define New Idiom with the entry; "Empty the Bar" goes on.
                editor.DefinitionName = "Typed here";
                Pick(load);
                Assert.Single(loadAsked);
                Assert.Contains("empties this bar", loadAsked[0]);
                Assert.True(define.IsChecked);
                Assert.Equal("Typed here", editor.DefinitionName);
                Assert.Contains("Diatonic Modal", Listed(editor));
                editor.LoadAskOverride = question => { loadAsked.Add(question); return true; };
                Pick(load);
                Assert.Equal(2, loadAsked.Count);
                Assert.True(load.IsChecked);
                Assert.Equal(string.Empty, editor.DefinitionName);
                editor.IdiomComboBox.IsDropDownOpen = false;
                Pump();

                // An ID chosen while none is loaded drops the list of installed idioms open
                // (D267), and is kept through the load.
                Click(editor.IdiomIdButton2);
                Pump();
                Assert.True(editor.IdiomComboBox.IsDropDownOpen);
                editor.IdiomComboBox.IsDropDownOpen = false;
                Pump();

                // A pick in the list loads a copy of that idiom: nothing asked, nothing
                // having been entered.
                PickListed(editor, name);
                Assert.Empty(asked);
                Assert.True(load.IsChecked);
                Assert.Equal(name, editor.IdiomComboBox.SelectedItem?.ToString());
                Assert.Equal(asset.Name, editor.DefinitionName);
                Assert.Equal("Diatonic Modal", editor.IdiomName);
                Assert.Equal("Palestrina", editor.StyleName);
                Assert.Equal(0.6, editor.AlephWeight, 3);
                var copied = Assert.Single(editor.StagedAttributes);
                Assert.Equal("Mode", copied.Name);
                Assert.NotSame(sourceAttribute, copied);
                Assert.Equal(1, editor.ResultSlot);

                // Loaded and not changed: another may be loaded without a question, its base
                // idiom and style with it.
                PickListed(editor, other);
                Assert.Empty(asked);
                Assert.Equal(other, editor.DefinitionName);
                Assert.Equal("12-Tone Row", editor.IdiomName);
                Assert.Equal("Motivic", editor.StyleName);
                Assert.Empty(editor.StagedAttributes);

                // Changed here: another pick asks; "Keep It" leaves the bar as it is and the
                // list on the idiom loaded.
                editor.DefinitionName = "Changed by hand";
                editor.FillAskOverride = question => { asked.Add(question); return false; };
                PickListed(editor, name);
                Assert.Single(asked);
                Assert.Contains(name, asked[0]);
                Assert.Equal("Changed by hand", editor.DefinitionName);
                Assert.Equal(other, editor.IdiomComboBox.SelectedItem?.ToString());
                Assert.Equal("12-Tone Row", editor.IdiomName);

                // Define New Idiom on an idiom changed here asks; "Keep It" stays on Load
                // Installed Idiom with everything.
                var emptyAsked = new List<string>();
                editor.DefineNewAskOverride = q => { emptyAsked.Add(q); return false; };
                Pick(define);
                Assert.Single(emptyAsked);
                Assert.True(load.IsChecked);
                Assert.Equal("Changed by hand", editor.DefinitionName);
                Assert.Equal(other, editor.IdiomComboBox.SelectedItem?.ToString());

                // "Empty the Bar": the base idioms back, the bar empty, the ID chosen kept.
                editor.DefineNewAskOverride = q => { emptyAsked.Add(q); return true; };
                Pick(define);
                Assert.Equal(2, emptyAsked.Count);
                Assert.True(define.IsChecked);
                Assert.Equal(string.Empty, editor.DefinitionName);
                Assert.Equal(-1, editor.IdiomComboBox.SelectedIndex);
                Assert.Contains("Diatonic Modal", Listed(editor));
                Assert.Null(editor.StyleComboBox.PickedEntry);
                Assert.Empty(editor.StagedAttributes);
                Assert.Equal(1, editor.ResultSlot);

                // Loaded and not changed: Define New Idiom takes it out without a question.
                editor.FillAskOverride = _ => true;
                Assert.True(editor.TryFillFromAsset(asset));
                Assert.True(load.IsChecked);
                Assert.Equal(name, editor.IdiomComboBox.SelectedItem?.ToString());
                Pick(define);
                Assert.Equal(2, emptyAsked.Count);
                Assert.True(define.IsChecked);
                Assert.Equal(string.Empty, editor.DefinitionName);

                // Installed as loaded: recorded, no question about System Assets, since
                // nothing recorded under that name differs.
                Assert.True(editor.TryFillFromAsset(asset));
                var replaceAsked = new List<string>();
                dialog.ReplaceIdiomAssetAskOverride = q => { replaceAsked.Add(q); return true; };
                Click(editor.PlaceButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Empty(replaceAsked);
                Assert.False(dialog.IdiomBar.IsOpen);
                Assert.Equal(name, dialog.IdiomSet[1].Name);

                // The installed idiom opened for changing: both greyed, neither checked, the
                // base idioms listed, and a load refused.
                Click(dialog.IdiomButton2);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                Assert.True(dialog.IdiomBar.IsOpen);
                Assert.False(load.IsEnabled);
                Assert.False(define.IsEnabled);
                Assert.False(load.IsChecked);
                Assert.False(define.IsChecked);
                Assert.Contains("Diatonic Modal", Listed(editor));
                Assert.Equal("Diatonic Modal", editor.IdiomName);
                Assert.False(editor.TryFillFromAsset(asset));

                // The next new idiom starts on Define New Idiom with the base idioms, even
                // when the bar was closed under Load Installed Idiom.
                Click(editor.CancelIdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                Pick(load);
                editor.IdiomComboBox.IsDropDownOpen = false;
                Click(editor.CancelIdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                Assert.True(load.IsEnabled);
                Assert.True(define.IsChecked);
                Assert.Contains("Diatonic Modal", Listed(editor));
                Assert.Empty(notices);
            }
            finally
            {
                dialog.Close();
                IdiomAssetRegistry.Instance.Delete(asset.Name);
                IdiomAssetRegistry.Instance.Delete(other);
            }
        });
    }

    /// <summary>The entries of the Idiom list, as it shows them.</summary>
    private static List<string> Listed(IdiomSpecControl editor) =>
        editor.IdiomComboBox.Items.Cast<object>().Select(i => i.ToString() ?? string.Empty).ToList();

    /// <summary>What a pick in the Idiom list does: the entry of that name is selected.</summary>
    private static void PickListed(IdiomSpecControl editor, string entry)
    {
        editor.IdiomComboBox.SelectedItem = editor.IdiomComboBox.Items.Cast<object>().Single(i => i.ToString() == entry);
        Pump();
    }

    /// <summary>What a click on a radio button does: it is checked, then Click is raised.</summary>
    private static void Pick(System.Windows.Controls.RadioButton radio)
    {
        radio.IsChecked = true;
        Click(radio);
        Pump();
    }

    private static double EdgeIn(FrameworkElement element, FrameworkElement within) =>
        element.TranslatePoint(new Point(0, 0), within).X;

    private static double TopIn(FrameworkElement element, FrameworkElement within) =>
        element.TranslatePoint(new Point(0, 0), within).Y;

    private static void PickPalestrina(IdiomSpecControl editor)
    {
        var category = editor.StyleComboBox.Items.OfType<DropListSubmenu>().Single();
        typeof(DropList).GetMethod("PickSubmenuEntry", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(editor.StyleComboBox, new object[] { category, "Palestrina" });
        Pump();
    }

    private static CompositionDialog OffScreen() => new()
    {
        Left = -20000, Top = -20000,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void Click(ButtonBase button) =>
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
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

    private static void EnsureApplicationResources()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox", "MenuStyles" })
        {
            var source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute);
            if (app.Resources.MergedDictionaries.Any(d => d.Source == source)) continue;
            try { app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source }); } catch { }
        }
    }
}
