using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His order 2026-10-26 for the Channel Properties dialog: the channel number in its
    /// colour, the name editable, the text wrapping, an OK button. Nothing is written until
    /// OK; the red X writes nothing. A channel made from a pool resource renames the
    /// resource with it, so mirroring the resource back cannot restore the old name.
    /// </summary>
    public class ChannelPropertiesDialogTests
    {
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

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void Invoke(ChannelPropertiesDialog dlg, string method)
            => typeof(ChannelPropertiesDialog).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(dlg, null);

        [Fact]
        public void RenameChannel_RenamesThePoolResourceToo_AndMarksThePieceChanged()
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
            var cello = comp.ChannelResources.Add(new ChannelResource { Name = "Cello" });
            var division = new FormDivision { Label = "A" };
            division.ChannelInstantiations.Add(cello.Id);
            comp.SketchForm.Members.Add(division);
            comp.SyncSurfaceChannelsToInstantiations();
            var channel = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
            comp.MarkSaved();

            Assert.True(comp.RenameChannel(channel.ChannelIndex, "Violoncello"));

            Assert.Equal("Violoncello", channel.Name);
            Assert.Equal("Violoncello", cello.Name);
            Assert.True(comp.HasUnsavedChanges);
            comp.RefreshMaterializedChannelsFromResources();
            Assert.Equal("Violoncello", channel.Name);
            Assert.False(comp.RenameChannel(999, "Nothing"));
        }

        [Fact]
        public void Ok_WritesTheNameAndMonophonic_TheRedX_WritesNothing()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(2)!;
                meta.Name = "Flute";
                meta.IsMonophonic = true;

                var dlg = new ChannelPropertiesDialog(2, meta, comp);
                try
                {
                    ((TextBox)dlg.FindName("NameBox")).Text = "Piccolo";
                    ((CheckBox)dlg.FindName("MonophonicCheck")).IsChecked = false;
                    Assert.Equal("Flute", meta.Name);
                    Assert.True(meta.IsMonophonic);
                    Invoke(dlg, "Cancel");
                    Assert.Equal("Flute", meta.Name);
                    Assert.True(meta.IsMonophonic);
                }
                finally { dlg.Close(); }

                dlg = new ChannelPropertiesDialog(2, meta, comp);
                try
                {
                    var number = (Run)dlg.FindName("ChannelNumberRun");
                    Assert.Equal("2", number.Text);
                    Assert.Equal(NoteChannelColors.FillColor(2), ((SolidColorBrush)number.Foreground).Color);

                    ((TextBox)dlg.FindName("NameBox")).Text = "  Piccolo ";
                    ((CheckBox)dlg.FindName("MonophonicCheck")).IsChecked = false;
                    Invoke(dlg, "Accept");
                    Assert.Equal("Piccolo", meta.Name);
                    Assert.False(meta.IsMonophonic);
                }
                finally { dlg.Close(); }
            });
        }

        /// <summary>His order 2026-10-27: a Cancel button beside OK, doing what the red X does.</summary>
        [Fact]
        public void CancelButton_StandsAfterOk_AndClosesWithoutWriting()
        {
            RunOnStaThread(() =>
            {
                var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var meta = comp.GetChannelMetadata(1)!;
                meta.Name = "Oboe";
                meta.IsMonophonic = true;

                var dlg = new ChannelPropertiesDialog(1, meta, comp)
                {
                    Left = -10000, Top = -10000, ShowActivated = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                };
                try
                {
                    var ok = (Button)dlg.FindName("OkButton");
                    var cancel = (Button)dlg.FindName("CancelButton");
                    Assert.Equal("Cancel", cancel.Content);
                    var row = (Panel)cancel.Parent;
                    Assert.Equal(row.Children.IndexOf(ok) + 1, row.Children.IndexOf(cancel));

                    dlg.Show();
                    ((TextBox)dlg.FindName("NameBox")).Text = "Cor anglais";
                    ((CheckBox)dlg.FindName("MonophonicCheck")).IsChecked = false;
                    ((System.Windows.Input.RoutedCommand)cancel.Command).Execute(null, cancel);

                    Assert.False(dlg.IsVisible);
                    Assert.Equal("Oboe", meta.Name);
                    Assert.True(meta.IsMonophonic);
                }
                finally { dlg.Close(); }
            });
        }
    }
}
