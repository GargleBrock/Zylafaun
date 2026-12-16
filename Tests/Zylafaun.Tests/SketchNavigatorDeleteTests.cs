using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// His report 2026-11-25: sections added to a composition, then Delete All Children on
/// the Navigator's root: "the children are deleted from the sketch window but not the
/// navigation window." The Sketch refreshed the Navigator's tree only while the sketch
/// held members, so an emptied sketch left the deleted sections on show. The tree now
/// rebuilds to the composition alone.
/// </summary>
public class SketchNavigatorDeleteTests
{
    [Fact]
    public void Delete_all_children_on_the_root_leaves_the_navigator_showing_the_composition_alone()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Sonatina" };
            comp.SketchForm.Members.Add(new FormSection { Label = "Section 1" });
            comp.SketchForm.Members.Add(new FormSection { Label = "Section 2" });
            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                view.SetComposition(comp);
                Pump();

                // The tree the Navigator was handed. In the program the main window holds
                // it; a test window is not the main window, so it is handed over here.
                const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                var treeField = typeof(SketchView).GetField("_navigatorTreeRoot", f)!;
                var tree = SketchFormTreeRoot.From("Sonatina — sketch", comp.SketchForm)!;
                treeField.SetValue(view, tree);
                Assert.Equal(2, tree.RootNode.Children.Count);

                view.DeleteMemberFromNavigator(null, childrenOnly: true);
                Pump();

                Assert.Empty(comp.SketchForm.Members);
                Assert.Same(tree, treeField.GetValue(view));
                Assert.Empty(tree.RootNode.Children);
                Assert.Equal("Sonatina — sketch", tree.RootNode.Name);
            }
            finally
            {
                window.Close();
            }
        });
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
}
