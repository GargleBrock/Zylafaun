using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 eighth amendment: pictures of the two surfaces the 48 MIDI numbers changed, for
    /// a session to look at, and a run of the Audio/MIDI dialog's refusal of a device that
    /// another port has. Does nothing unless MIDI_PORTS_PICTURE_OUT names a folder. Then,
    /// with every window placed off the screen: (1) the staff's channel entry, opened on a
    /// treble staff, is drawn to channel-entry.png, and the widths of its Transposition row
    /// are written to the test's output; (2) the Audio/MIDI dialog is opened on a settings
    /// file of its own in that folder (his settings are not read or written), its MIDI bar
    /// open, and drawn to audio-midi-dialog.png; the first output device Windows offers is
    /// picked for port 1 and then for port 2, and the dialog is drawn again to
    /// audio-midi-dialog-refused.png. The dialog is closed without OK, which closes the
    /// device.
    /// </summary>
    public class MidiPortsPictureProbe
    {
        private readonly Xunit.Abstractions.ITestOutputHelper _out;
        public MidiPortsPictureProbe(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

        [Fact]
        public void Writes_pictures_of_the_channel_entry_and_the_audio_midi_dialog()
        {
            string? outDir = Environment.GetEnvironmentVariable("MIDI_PORTS_PICTURE_OUT");
            if (string.IsNullOrEmpty(outDir)) return;
            Directory.CreateDirectory(outDir);

            Exception? error = null;
            var lines = new System.Collections.Generic.List<string>();
            var t = new Thread(() =>
            {
                try
                {
                    EnsureApplicationResources();
                    DrawChannelEntry(outDir, lines);
                    DrawDialog(outDir, lines);
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            foreach (var line in lines) _out.WriteLine(line);
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void DrawChannelEntry(string outDir, System.Collections.Generic.List<string> lines)
        {
            var entry = new SurfaceChannelInitializationControl();
            entry.Open(ClefType.TrebleG);
            var window = OffScreen(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30)),
                Padding = new Thickness(10),
                Child = entry,
            });
            window.SizeToContent = SizeToContent.WidthAndHeight;
            window.Show();
            try
            {
                Pump();
                var channel = (FrameworkElement)entry.FindName("MidiChannelComboBox");
                var program = (FrameworkElement)entry.FindName("MidiProgramComboBox");
                double Right(FrameworkElement e) => e.TransformToAncestor(entry).Transform(new Point(e.ActualWidth, 0)).X;
                lines.Add($"channel entry: width {entry.ActualWidth:0.#}; Channel list width {channel.ActualWidth:0.#}, right edge {Right(channel):0.#}; Instrument list width {program.ActualWidth:0.#}, right edge {Right(program):0.#}");
                lines.Add($"channel entry: Channel list shows '{((DropList)channel).PickedEntry}', groups: {string.Join(", ", ((DropList)channel).Items.Cast<DropListSubmenu>().Select(g => g.Label))}");
                Save((FrameworkElement)window.Content, Path.Combine(outDir, "channel-entry.png"));
            }
            finally { window.Close(); }
        }

        private static void DrawDialog(string outDir, System.Collections.Generic.List<string> lines)
        {
            var store = new SharedSettingsStore(Path.Combine(outDir, "probe-settings.json"));
            var settings = store.Load();
            settings.AudioMidiDialogOpenBar = "MIDI";
            store.Save(settings);

            var dialog = new AudioSettingsDialog(store)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000, Top = -32000,
                ShowActivated = false, ShowInTaskbar = false,
            };
            dialog.Show();
            try
            {
                Pump();
                var root = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
                Save(root, Path.Combine(outDir, "audio-midi-dialog.png"));

                var port1 = (DropList)dialog.FindName("MidiOutPort1DeviceList");
                var port2 = (DropList)dialog.FindName("MidiOutPort2DeviceList");
                var status = (TextBlock)dialog.FindName("StatusText");
                var entries = port1.Items.Cast<string>().ToList();
                lines.Add($"dialog: port 1 list holds {string.Join(" | ", entries)}; shows '{port1.SelectedItem}'");
                if (entries.Count < 2) { lines.Add("dialog: Windows offers no MIDI output device; the refusal was not run."); return; }

                var picked = typeof(AudioSettingsDialog).GetMethod("MidiOutPortDevicePicked", BindingFlags.Instance | BindingFlags.NonPublic)!;
                port1.SelectedItem = entries[1];
                picked.Invoke(dialog, new object[] { 0 });
                Pump();
                lines.Add($"dialog: after {entries[1]} picked for port 1: port 1 open = {Zylafaun.Services.Midi.MidiOutputService.Instance.IsPortOpen(0)}; status line '{status.Text}'");

                port2.SelectedItem = entries[1];
                picked.Invoke(dialog, new object[] { 1 });
                Pump();
                lines.Add($"dialog: after the same device picked for port 2: port 2 list shows '{port2.SelectedItem}'; port 2 open = {Zylafaun.Services.Midi.MidiOutputService.Instance.IsPortOpen(1)}; status line '{status.Text}'");
                Save(root, Path.Combine(outDir, "audio-midi-dialog-refused.png"));
            }
            finally
            {
                dialog.Close();
                Pump();
                lines.Add($"dialog: closed without OK: port 1 open = {Zylafaun.Services.Midi.MidiOutputService.Instance.IsPortOpen(0)}");
            }
        }

        private static Window OffScreen(UIElement content) => new Window
        {
            Content = content,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000, Top = -32000,
            ShowActivated = false, ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
        };

        private static void Save(FrameworkElement element, string path)
        {
            int w = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(element);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(path);
            encoder.Save(file);
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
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
    }
}
