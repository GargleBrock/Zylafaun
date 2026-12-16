using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The keypad shortcut's search for a keypad host walks every visual in the window
/// that received the key. A Viewbox whose Child was set and then set back to null —
/// the Palette Creation Studio's preview area after Save empties it — keeps an EMPTY
/// SLOT in its inner container visual: the visual-child count is 1 and the child is
/// null. The walk crashed the program on that slot (seen 2026-10-23 21:53, the
/// palette thread); it must step over it.
/// </summary>
public class KeypadShortcutTreeWalkTests
{
    [Fact]
    public void TheHostSearchStepsOverAnEmptiedViewboxSlot()
    {
        RunOnStaThread(() =>
        {
            var viewbox = new Viewbox { Child = new Border { Width = 10, Height = 10 } };
            viewbox.Child = null;

            // The state under test, proved before the walk is asked to survive it: the
            // emptied Viewbox still has one visual child (its container), and that
            // container has one visual child, which is null.
            Assert.Equal(1, VisualTreeHelper.GetChildrenCount(viewbox));
            var container = VisualTreeHelper.GetChild(viewbox, 0);
            Assert.Equal(1, VisualTreeHelper.GetChildrenCount(container));
            Assert.Null(VisualTreeHelper.GetChild(container, 0));

            var window = new Window { Content = viewbox };

            var (host, focusIsInside) = KeypadShortcut.FindHost(null, window);

            Assert.Null(host);
            Assert.False(focusIsInside);
        });
    }

    /// <summary>
    /// The search went down every element twice — through its visual children and again
    /// through its logical children — and an element held as a Border's Child is both, so
    /// each level doubled the work: a window sixty elements deep took 2^60 steps. A key
    /// press with no keypad host on screen (the Sketch tab in front) froze the program for
    /// good, its UI thread spinning in FirstHostIn (dump of his copy, 2026-11-25, as he
    /// tried to close it). Each element is now visited once.
    /// </summary>
    [Fact]
    public void TheHostSearchVisitsEachElementOnceInADeepWindow()
    {
        RunOnStaThread(() =>
        {
            var root = new Border();
            var innermost = root;
            for (int depth = 0; depth < 60; depth++)
            {
                var next = new Border();
                innermost.Child = next;
                innermost = next;
            }
            innermost.Child = new TextBlock { Text = "no keypad here" };

            var window = new Window { Content = root };

            var (host, focusIsInside) = KeypadShortcut.FindHost(null, window);

            Assert.Null(host);
            Assert.False(focusIsInside);
        }, TimeSpan.FromSeconds(20));
    }

    private static void RunOnStaThread(ThreadStart testBody, TimeSpan? limit = null)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try { testBody(); }
            catch (Exception ex) { exception = ex; }
        })
        { IsBackground = true };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (limit is { } l)
        {
            if (!thread.Join(l))
                throw new Xunit.Sdk.XunitException($"The search had not finished after {l.TotalSeconds:0} s.");
        }
        else
        {
            thread.Join();
        }

        if (exception is not null)
            throw new Xunit.Sdk.XunitException(exception.ToString());
    }
}
