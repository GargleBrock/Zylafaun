using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D577: the strip of numbers over the keyboard and the toggle over it, in the real piano
    /// roll. Called from <see cref="PianoRollKeyboardAlignmentTests"/>, whose one view in one
    /// off-screen window is the only one a test run can hold.
    /// </summary>
    internal static class TranspositionStripChecks
    {
        private static List<ZyNote> Notes(Composition c) => c.Measures
            .SelectMany(m => m.ChannelBars).Where(b => b != null).SelectMany(b => b.Events).OfType<ZyNote>().ToList();

        private static int[] Pitches(Composition c) => Notes(c).Select(n => n.MidiNoteNum).ToArray();

        // One press, a drag by whole numbers (positive: to the left, toward higher numbers), one release.
        private static void Drag(PianoRollView view, int numbers)
        {
            view.TransposeStrip.BeginDrag();
            for (int i = 0; i < Math.Abs(numbers) * 4; i++)
                view.TransposeStrip.DragBy(-Math.Sign(numbers) * TranspositionStrip.NumberSpacing / 4);
            view.TransposeStrip.EndDrag();
        }

        public static void Run(PianoRollView view, PianoRollViewModel vm, Action<int> pump)
        {
            var c = vm.Composition!;
            var strip = view.TransposeStrip;
            vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
            pump(50);
            UndoRedoManager.Instance.Clear();
            var before = Pitches(c);

            // Both stand over the keyboard, as wide as it is.
            // (within the half pixel a size is rounded by at 225%).
            Assert.InRange(view.TransposeUnitButton.ActualWidth, 53.5, 54.5);
            Assert.InRange(view.TransposeUnitButton.ActualHeight, 15.5, 16.5);
            Assert.InRange(strip.ActualWidth, 52.5, 54);
            Assert.InRange(strip.ActualHeight, 14.5, 16);
            Assert.Equal("Degrees", view.TransposeUnitButton.Content);

            // The toggle: semitones, the bottom edge lit.
            Click(view);
            Assert.Equal("Semitones", view.TransposeUnitButton.Content);
            Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(view.TransposeUnitButton));

            // Nothing selected: left raises every note, right lowers it; each drag one undo step.
            Drag(view, 3);
            Assert.Equal(3, strip.Value);
            Assert.Equal(before.Select(p => p + 3), Pitches(c));
            pump(50);
            Assert.Equal(3, strip.Value);              // it stays, so the same notes can be dragged on
            Drag(view, -5);
            Assert.Equal(-2, strip.Value);
            Assert.Equal(before.Select(p => p - 2), Pitches(c));
            UndoRedoManager.Instance.Undo();
            pump(50);
            Assert.Equal(before.Select(p => p + 3), Pitches(c));
            Assert.Equal(0, strip.Value);              // an undo: counted from here again
            UndoRedoManager.Instance.Undo();
            Assert.Equal(before, Pitches(c));
            Assert.False(UndoRedoManager.Instance.CanUndo);

            // A press let go without moving is no undo step.
            strip.BeginDrag();
            strip.EndDrag();
            Assert.False(UndoRedoManager.Instance.CanUndo);

            // One note selected: it alone moves, and stays selected; with another selected the number is 0.
            var notes = Notes(c);
            vm.SelectEvents(new ChannelEvent[] { notes[0] }, additive: false);
            pump(50);
            Drag(view, 2);
            pump(50);
            Assert.Equal(2, strip.Value);
            Assert.Equal(before[0] + 2, notes[0].MidiNoteNum);
            Assert.Equal(before.Skip(1), Pitches(c).Skip(1));
            Assert.Same(notes[0], Assert.Single(vm.SelectedEvents));
            vm.SelectEvents(new ChannelEvent[] { notes[1] }, additive: false);
            pump(50);
            Assert.Equal(0, strip.Value);
            Assert.Equal(before[0] + 2, notes[0].MidiNoteNum);
            UndoRedoManager.Instance.Undo();
            pump(50);
            Assert.Equal(before, Pitches(c));

            // Degrees with no key declared: the toggle turns to what the notes really move by.
            vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
            pump(50);
            bool scaled = Services.Editing.AdjustableTransposition.PlaceIn(c, 1, 0).Scale != null;
            Click(view);
            Assert.Equal("Degrees", view.TransposeUnitButton.Content);
            Drag(view, 1);
            Assert.Equal(scaled ? "Degrees" : "Semitones", view.TransposeUnitButton.Content);
            UndoRedoManager.Instance.Undo();
            pump(50);
            Assert.Equal(before, Pitches(c));
            if (!scaled) Click(view);
            Assert.Equal("Degrees", view.TransposeUnitButton.Content);

            // The music changed some other way: the number is counted anew.
            Click(view);
            Drag(view, 1);
            Assert.Equal(1, strip.Value);
            Notes(c)[0].OwningBar!.AnnounceEventChangedInPlace();
            Assert.Equal(0, strip.Value);
            UndoRedoManager.Instance.Undo();
            pump(50);
            Click(view);
            Assert.Equal(before, Pitches(c));
            UndoRedoManager.Instance.Clear();
        }

        private static void Click(PianoRollView view)
            => view.TransposeUnitButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

        /// <summary>
        /// Only with TRANSPOSE_STRIP_PROBE_OUT naming a folder: the corner drawn at his screen's
        /// scale, and, with TRANSPOSE_STRIP_PROBE_PIECE naming a .zycomp, how long one number of a
        /// drag over every note of it takes.
        /// </summary>
        public static void Probe(PianoRollView view, PianoRollViewModel vm, Action<Composition> open, Action<int> pump)
        {
            if (Environment.GetEnvironmentVariable("TRANSPOSE_STRIP_PROBE_OUT") is not { Length: > 0 } folder) return;
            var said = new List<string>();
            if (Environment.GetEnvironmentVariable("TRANSPOSE_STRIP_PROBE_PIECE") is { Length: > 0 } path)
            {
                open(CompositionFileService.Load(path).Composition);
                pump(500);
                var c = vm.Composition!;
                if (Services.Editing.AdjustableTransposition.PlaceIn(c, 1, 0).Scale == null)
                    c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(7, "Mixolydian")));
                vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
                pump(100);
                foreach (bool degrees in new[] { true, false })
                {
                    if (!degrees) Click(view);
                    var before = Pitches(c);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    view.TransposeStrip.BeginDrag();
                    said.Add($"{Path.GetFileName(path)}: {before.Length} notes, {view.TransposeUnitButton.Content}; press {clock.ElapsedMilliseconds} ms; limits {view.TransposeStrip.Minimum} to {view.TransposeStrip.Maximum}");
                    for (int i = 1; i <= 4; i++)
                    {
                        clock.Restart();
                        view.TransposeStrip.DragBy(-TranspositionStrip.NumberSpacing);
                        said.Add($"  number {view.TransposeStrip.Value}: {clock.ElapsedMilliseconds} ms");
                        pump(30);
                    }
                    clock.Restart();
                    view.TransposeStrip.EndDrag();
                    said.Add($"  release: {clock.ElapsedMilliseconds} ms; {vm.StatusText}");
                    pump(300);
                    Corner(view, Path.Combine(folder, degrees ? "corner-degrees.png" : "corner-semitones.png"));
                    clock.Restart();
                    UndoRedoManager.Instance.Undo();
                    said.Add($"  undo: {clock.ElapsedMilliseconds} ms; as before: {before.SequenceEqual(Pitches(c))}");
                    pump(300);
                }
                Click(view);
            }
            File.WriteAllLines(Path.Combine(folder, "transpose-strip-probe.txt"), said);
        }

        // The top left of the view, at 225%.
        private static void Corner(PianoRollView view, string png)
        {
            const double scale = 2.25;
            var whole = new RenderTargetBitmap((int)(view.ActualWidth * scale), (int)(view.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            whole.Render(view);
            var part = new CroppedBitmap(whole, new Int32Rect(0, 0, Math.Min(700, whole.PixelWidth), Math.Min(420, whole.PixelHeight)));
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(part));
            using var file = File.Create(png);
            encoder.Save(file);
        }
    }
}
