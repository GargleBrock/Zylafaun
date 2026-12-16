using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A probe, not a test of anything: with the environment variable
    /// COMP_INIT_PICTURE set to a file path, it opens a Composition Initialization
    /// window off screen and writes pictures of it beside that path: as it opens
    /// ("-start"), with the idiom editor's bar open ("-idiom", and the editor alone,
    /// larger, "-idiom-editor"), and with the attribute create bar open
    /// ("-attributes"). A text file beside them gives the measured widths. Nothing
    /// is saved anywhere. Without the variable it does nothing.
    /// </summary>
    public class CompositionDialogPictureProbe
    {
        [Fact]
        public void Writes_pictures_of_the_Composition_Initialization_window()
        {
            string? path = Environment.GetEnvironmentVariable("COMP_INIT_PICTURE");
            if (string.IsNullOrWhiteSpace(path)) return;

            TestApplication.RunOnApplicationThread(() =>
            {
                var report = new StringBuilder();
                var dialog = new CompositionDialog
                {
                    Left = -20000, Top = -20000,
                    ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                };
                dialog.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(400));
                    SavePicture(Content(dialog), Beside(path, "-start"), 2);

                    Click(dialog.IdiomButton);
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(900));
                    var editor = dialog.IdiomSpecPanel;
                    report.AppendLine($"window content {Content(dialog).ActualWidth:0.0} x {Content(dialog).ActualHeight:0.0}");
                    report.AppendLine($"idiom editor {editor.ActualWidth:0.0} x {editor.ActualHeight:0.0}");
                    report.AppendLine($"idiom attribute list {editor.IdiomAttributesList.ActualWidth:0.0} x {editor.IdiomAttributesList.ActualHeight:0.0}");
                    report.AppendLine($"attribute button column {editor.AttributeButtonArea.ActualWidth:0.0} x {editor.AttributeButtonArea.ActualHeight:0.0}");
                    SavePicture(Content(dialog), Beside(path, "-idiom"), 2);
                    SavePicture(editor, Beside(path, "-idiom-editor"), 3);

                    Click(dialog.AddCompositionAttributeButton);
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(900));
                    var definer = dialog.AttributeDefiner;
                    report.AppendLine($"attribute create bar: Search by \"{definer.SearchModeToggle.Content}\", symbol list {definer.SymbolList.Items.Count} entries, "
                        + $"first \"{definer.SymbolList.Items.Cast<object>().FirstOrDefault()}\", last \"{definer.SymbolList.Items.Cast<object>().LastOrDefault()}\"");
                    var grid = (FrameworkElement)definer.AttributeColumn.Parent;
                    report.AppendLine($"window content {Content(dialog).ActualWidth:0.0} wide; attribute create bar {definer.ActualWidth:0.0} wide; its sections {grid.ActualWidth:0.0} x {grid.ActualHeight:0.0}, "
                        + $"left edge at {grid.TranslatePoint(new Point(0, 0), definer).X:0.0}, right edge at {grid.TranslatePoint(new Point(grid.ActualWidth, 0), definer).X:0.0}; "
                        + $"Attribute column {definer.AttributeColumn.ActualWidth:0.0} x {definer.AttributeColumn.ActualHeight:0.0}; "
                        + $"Atom column {definer.CentreColumn.ActualWidth:0.0} x {definer.CentreColumn.ActualHeight:0.0}; "
                        + $"atom list right edge at {definer.AtomListColumn.TranslatePoint(new Point(definer.AtomListColumn.ActualWidth, 0), definer).X:0.0}");
                    SavePicture(Content(dialog), Beside(path, "-attributes"), 2);
                }
                finally
                {
                    File.WriteAllText(path + ".txt", report.ToString());
                    dialog.Close();
                }
            });
        }

        private static FrameworkElement Content(Window window) =>
            (FrameworkElement)VisualTreeHelper.GetChild(window, 0);

        private static void Click(ButtonBase button) =>
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

        private static string Beside(string path, string suffix) =>
            Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + suffix + Path.GetExtension(path));

        private static void SavePicture(FrameworkElement element, string path, double scale)
        {
            var picture = new RenderTargetBitmap(
                (int)Math.Ceiling(element.ActualWidth * scale), (int)Math.Ceiling(element.ActualHeight * scale),
                96 * scale, 96 * scale, PixelFormats.Pbgra32);
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null,
                    new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
            picture.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var file = File.Create(path);
            encoder.Save(file);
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
