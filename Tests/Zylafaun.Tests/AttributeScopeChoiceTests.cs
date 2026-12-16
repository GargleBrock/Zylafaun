using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D469 (his words 2026-11-08): the asset creation control's Global and Local are tick
/// boxes, not radio buttons. Local, ticked at rest, sends the attribute to the host's place
/// (in the sketch, the composition's local palette, saved with the composition); Global
/// sends it to the system attribute library; both may be ticked. The library is never the
/// user's real one here: every control gets a stand-in through its test seams.
/// </summary>
public class AttributeScopeChoiceTests : IDisposable
{
    private readonly string _tempFolder =
        Path.Combine(Path.GetTempPath(), "ZylafaunScopeChoiceTests_" + Guid.NewGuid().ToString("N"));

    public AttributeScopeChoiceTests() => Directory.CreateDirectory(_tempFolder);

    public void Dispose()
    {
        try { Directory.Delete(_tempFolder, recursive: true); } catch { }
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

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>A stand-in system library: a name list, and the errors the control reports.</summary>
    private sealed class FakeLibrary
    {
        public readonly List<ZyAttribute> Added = new();
        public readonly HashSet<string> Holds = new();
        public readonly List<string> Errors = new();

        public void Attach(AttributeDefinitionControl control)
        {
            control.SystemLibraryHolds = name => Holds.Contains(name);
            control.SystemLibraryAdd = a => { if (!Holds.Add(a.Name)) return false; Added.Add(a); return true; };
            control.ErrorSink = Errors.Add;
        }
    }

    private static ZyAttribute Sample(string name = "Swell") => new()
    {
        Name = name,
        PrimarySymbol = ZySymbol.Tempo,
        TimeShape = BasicCurveShape.Constant,
        Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64", Value = "90" } },
    };

    private static bool Submit(AttributeDefinitionControl control) =>
        (bool)typeof(AttributeDefinitionControl)
            .GetMethod("SubmitAttribute", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(control, null)!;

    private static (AttributeDefinitionControl control, FakeLibrary library, List<ZyAttribute> host) Fixture()
    {
        var control = new AttributeDefinitionControl { DestinationName = "Palette" };
        var library = new FakeLibrary();
        library.Attach(control);
        var host = new List<ZyAttribute>();
        control.AttributeDefined += (_, e) => host.Add(e.Attribute);
        return (control, library, host);
    }

    private static void Tick(AttributeDefinitionControl control, bool global, bool local)
    {
        control.GlobalAttributeCheck.IsChecked = global;
        control.LocalAttributeCheck.IsChecked = local;
    }

    [Fact]
    public void At_rest_Local_is_ticked_and_Global_is_not_and_both_are_tick_boxes()
    {
        RunOnStaThread(() =>
        {
            var (control, _, _) = Fixture();
            Assert.IsType<System.Windows.Controls.CheckBox>(control.GlobalAttributeCheck);
            Assert.IsType<System.Windows.Controls.CheckBox>(control.LocalAttributeCheck);
            Assert.False(control.GlobalAttributeCheck.IsChecked);
            Assert.True(control.LocalAttributeCheck.IsChecked);
            Assert.Equal("Add attribute to Palette", control.AddAttributeToButton.Content);
        });
    }

    [Fact]
    public void Local_alone_goes_to_the_host_only()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            control.LoadAttribute(Sample());
            Assert.True(Submit(control));
            Assert.Equal("Swell", Assert.Single(host).Name);
            Assert.Empty(library.Added);
        });
    }

    [Fact]
    public void Global_alone_goes_to_the_library_only_and_the_caption_says_Library()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            control.LoadAttribute(Sample());
            Tick(control, global: true, local: false);
            Assert.Equal("Add attribute to Library", control.AddAttributeToButton.Content);
            Assert.True(Submit(control));
            Assert.Empty(host);
            Assert.Equal("Swell", Assert.Single(library.Added).Name);
        });
    }

    [Fact]
    public void Both_ticked_goes_to_both_and_the_library_gets_its_own_copy()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            control.LoadAttribute(Sample());
            Tick(control, global: true, local: true);
            Assert.Equal("Add attribute to Palette", control.AddAttributeToButton.Content);
            Assert.True(Submit(control));
            var local = Assert.Single(host);
            var global = Assert.Single(library.Added);
            Assert.Equal(local.Name, global.Name);
            Assert.NotSame(local, global);
        });
    }

    [Fact]
    public void Neither_ticked_is_refused_and_the_entry_stays()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            control.LoadAttribute(Sample());
            Tick(control, global: false, local: false);
            Assert.False(Submit(control));
            Assert.Empty(host);
            Assert.Empty(library.Added);
            Assert.Single(library.Errors);
            Assert.Equal("Swell", control.AttributeNameBox.Text);
        });
    }

    [Fact]
    public void A_name_the_library_holds_is_refused_before_the_host_is_asked()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            library.Holds.Add("Swell");
            control.LoadAttribute(Sample());
            Tick(control, global: true, local: true);
            Assert.False(Submit(control));
            Assert.Empty(host);
            Assert.Empty(library.Added);
            Assert.Contains("already has", Assert.Single(library.Errors));
            Assert.Equal("Swell", control.AttributeNameBox.Text);
        });
    }

    [Fact]
    public void After_a_submit_the_pair_is_back_at_rest()
    {
        RunOnStaThread(() =>
        {
            var (control, _, _) = Fixture();
            control.LoadAttribute(Sample());
            Tick(control, global: true, local: false);
            Assert.True(Submit(control));
            Assert.False(control.GlobalAttributeCheck.IsChecked);
            Assert.True(control.LocalAttributeCheck.IsChecked);
            Assert.Equal("Add attribute to Palette", control.AddAttributeToButton.Content);
        });
    }

    [Fact]
    public void A_host_with_its_own_rule_hides_the_pair_and_takes_every_submit()
    {
        RunOnStaThread(() =>
        {
            var (control, library, host) = Fixture();
            control.ShowsScopeChoice = false;
            Assert.Equal(Visibility.Collapsed, control.ScopeLane.Visibility);
            control.LoadAttribute(Sample());
            Tick(control, global: true, local: false);   // hidden, so not read
            Assert.True(Submit(control));
            Assert.Single(host);
            Assert.Empty(library.Added);
        });
    }

    // ── The composition's local palette, saved with the composition ──

    [Fact]
    public void The_sketch_palette_rides_in_the_composition_file_curve_and_all()
    {
        var comp = new Composition { Title = "Palette" };
        comp.SketchPalette.Add(Sample("Steady"));
        comp.SketchPalette.Add(new ZyAttribute
        {
            Name = "Swell",
            TimeShape = BasicCurveShape.Curve,
            TimeCurve = TimeCurve.Level(0.3),
            Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]" } },
        });

        string path = Path.Combine(_tempFolder, "palette.zycomp");
        CompositionFileService.Save(comp, path);
        var loaded = CompositionFileService.Load(path).Composition;

        Assert.Equal(new[] { "Steady", "Swell" }, loaded.SketchPalette.Select(a => a.Name));
        Assert.Equal(BasicCurveShape.Constant, loaded.SketchPalette[0].TimeShape);
        Assert.NotNull(loaded.SketchPalette[1].TimeCurve);
        Assert.Equal(ZySymbol.Tempo, Assert.Single(loaded.SketchPalette[1].Atoms).Symbol);
    }

    [Fact]
    public void A_composition_with_no_palette_writes_none_and_reads_back_empty()
    {
        var comp = new Composition { Title = "Bare" };
        Assert.Null(CompositionMapper.ToDto(comp).SketchPalette);

        string path = Path.Combine(_tempFolder, "bare.zycomp");
        CompositionFileService.Save(comp, path);
        Assert.Empty(CompositionFileService.Load(path).Composition.SketchPalette);
    }

    [Fact]
    public void In_the_sketch_Local_adds_to_the_composition_palette_and_each_composition_shows_its_own()
    {
        RunOnStaThread(() =>
        {
            var first = new Composition { Title = "First" };
            var second = new Composition { Title = "Second" };
            second.SketchPalette.Add(Sample("Kept"));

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
                var strip = (ObservableCollection<PaletteButtonDefinition>)typeof(SketchView)
                    .GetField("_paletteButtons", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var definer = (AttributeDefinitionControl)typeof(SketchView)
                    .GetField("AssetDefiner", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var library = new FakeLibrary();
                library.Attach(definer);

                view.SetComposition(first);
                Pump();
                Assert.Empty(strip);
                first.MarkSaved();

                // Add Asset with Local and Global both ticked.
                definer.LoadAttribute(Sample("Made"));
                Tick(definer, global: true, local: true);
                Assert.True(Submit(definer));
                Assert.Equal("Made", Assert.Single(strip).Attribute.Name);
                Assert.Same(strip[0].Attribute, Assert.Single(first.SketchPalette));
                Assert.True(first.HasUnsavedChanges);
                Assert.Equal("Made", Assert.Single(library.Added).Name);

                // Another composition brings its own palette; coming back brings this one.
                view.SetComposition(second);
                Pump();
                Assert.Equal("Kept", Assert.Single(strip).Attribute.Name);
                view.SetComposition(first);
                Pump();
                Assert.Equal("Made", Assert.Single(strip).Attribute.Name);

                // Delete takes the button off the strip and the composition's palette.
                first.MarkSaved();
                typeof(SketchView).GetMethod("RemoveFromLocalPalette", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { strip[0] });
                Assert.Empty(strip);
                Assert.Empty(first.SketchPalette);
                Assert.True(first.HasUnsavedChanges);

                // No composition, no buttons.
                view.SetComposition(null);
                Pump();
                Assert.Empty(strip);
            }
            finally { window.Close(); }
        });
    }
}
