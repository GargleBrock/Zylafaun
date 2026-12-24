using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D250 third amendment (2026-12-23): while the cursor moves, the Chord at the Cursor window
/// only grows. Each change of a window's size holds the drawing thread for a frame, and the
/// piano roll scrolls on that thread.
/// </summary>
public class CursorChordWindowSizeTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    /// Beat 1 is a plain fifth; beat 2 reaches far above the staff, so the window needs more room.
    private static Composition NarrowThenTall()
    {
        var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
        void Put(int channel, int beat, int pitch)
        {
            var bar = comp.Measures[0].GetChannelBar(channel)!;
            bar.AddEvent(new ZyNote((ulong)beat * Q, Q, pitch, channel: channel), comp);
        }
        foreach (int beat in new[] { 0, 1, 2, 3 }) { Put(1, beat, 60); Put(2, beat, beat == 1 ? 100 : 67); }
        return comp;
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void WithWindow(Action<CursorChordWindow> body) => TestApplication.RunOnApplicationThread(() =>
    {
        var window = new CursorChordWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try { body(window); }
        finally { window.Close(); }
    });

    private static double HeightAt(CursorChordWindow window, Composition comp, ulong at)
    {
        window.ShowChordAt(comp, at);
        window.UpdateLayout();
        return window.ActualHeight;
    }

    /// Calls close together, as frames of playback are. Several, because on a slow machine the
    /// first calls can be too far apart to count as a move.
    private static void Move(CursorChordWindow window, Composition comp, ulong at)
    {
        for (int i = 0; i < 6; i++) window.ShowChordAt(comp, at);
        window.UpdateLayout();
    }

    [Fact]
    public void WhileTheCursorMoves_TheWindowOnlyGrows_AndFitsAgainWhenItRests()
    {
        Assert.True(CursorChordWindow.HoldsSizeWhileTheCursorMoves);   // as shipped
        var comp = NarrowThenTall();
        WithWindow(window =>
        {
            double small = HeightAt(window, comp, 0);
            Move(window, comp, 0);
            double tall = HeightAt(window, comp, Q);
            Assert.True(tall > small + 5, $"the second chord needs more room: {small} then {tall}");
            Assert.Equal(tall, HeightAt(window, comp, 2 * Q));       // the small chord again: no change of size

            Pump(2000);
            window.UpdateLayout();
            Assert.Equal(small, window.ActualHeight);                // at rest it fits the chord shown

            // The next move takes the greatest size at once, so it changes size one time only.
            Move(window, comp, 2 * Q);
            Assert.Equal(tall, window.ActualHeight);
        });
    }

    [Fact]
    public void SingleSteps_FitEachChordAtOnce()
    {
        var comp = NarrowThenTall();
        WithWindow(window =>
        {
            double small = HeightAt(window, comp, 0);
            Thread.Sleep(200);
            double tall = HeightAt(window, comp, Q);
            Assert.True(tall > small + 5);
            Thread.Sleep(200);
            Assert.Equal(small, HeightAt(window, comp, 2 * Q));
        });
    }

    [Fact]
    public void AnotherPiece_DoesNotKeepTheSizeOfTheLast()
    {
        var first = NarrowThenTall();
        var second = NarrowThenTall();
        WithWindow(window =>
        {
            double small = HeightAt(window, first, 0);
            Move(window, first, 0);
            double tall = HeightAt(window, first, Q);
            Assert.Equal(tall, HeightAt(window, first, 2 * Q));
            Assert.Equal(small, HeightAt(window, second, 0));
            Move(window, second, 0);
            Assert.Equal(small, window.ActualHeight);
        });
    }
}
